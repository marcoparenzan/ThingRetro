import { snapshots } from './memory-view.js';

export const modes = ['160A','160B','320A','320B','320C','320D'];
export function pixelWidth(mode) { if (!modes.includes(mode)) throw new Error('Unknown MARIA mode'); return mode === '160B' ? 2 : ['320A','320C'].includes(mode) ? 8 : 4; }
export function registerIndex(data, x, palette, mode) {
    const width = pixelWidth(mode);
    if (!Number.isInteger(data) || data < 0 || data > 255 || !Number.isInteger(x) || !Number.isInteger(palette) || x < 0 || x >= width || palette < 0 || palette > 7) throw new Error('Invalid graphics input');
    const wide = ['160B','320B','320D'].includes(mode);
    const read = ['320B','320C'].includes(mode) ? 2 : ['320A','320D'].includes(mode) ? 3 : 0;
    const cellNumber = read >= 2 ? Math.floor(x / 2) : x;
    const cell = wide ? ((palette << 2) & 16) | (cellNumber === 0 ? (data & 12) | (data >> 6) : ((data & 3) << 2) | ((data >> 4) & 3)) : (palette << 2) | ((data >> (6 - cellNumber * 2)) & 3);
    if (!(cell & 3)) return 0;
    const second = (x & 1) !== 0;
    if (read === 2) return (cell & 16) | (second ? ((cell << 1) & 2) | ((cell >> 2) & 1) : (cell & 2) | ((cell >> 3) & 1));
    if (read === 3) return (cell & 28) | (second ? (cell << 1) & 2 : cell & 2);
    return cell;
}
export function approximateRgb(color) {
    const y = (color & 15) / 15, hue = color >> 4, angle = (hue - 1) * 2 * Math.PI / 15;
    const i = hue ? .22 * Math.cos(angle) : 0, q = hue ? .22 * Math.sin(angle) : 0;
    const channel = v => Math.trunc(Math.max(0,Math.min(255,v * 255)));
    return [channel(y + .956*i + .621*q),channel(y - .272*i - .647*q),channel(y - 1.106*i + 1.703*q)];
}
export function inspectDll(memory, registers, address, lines = 242) {
    if (!memory || memory.length !== 65536 || !registers || registers.length !== 32) throw new Error('A MARIA memory snapshot is required');
    if (!Number.isInteger(address) || address < 0 || address > 65535 || !Number.isInteger(lines) || lines < 1 || lines > 312) throw new Error('Invalid DLL bounds');
    const read = a => memory[a & 65535];
    const zones = []; let scanline = 0, writeMode = null;
    for (let z = 0; z < 312 && scanline < lines; z++) {
        const pointer = (address + z * 3) & 65535, control = read(pointer), high = read(pointer + 1), low = read(pointer + 2);
        if ([control,high,low].some(b => b < 0)) return { zones, incomplete: true, reason: 'DLL contains unavailable bytes' };
        const zone = { pointer, start: scanline, lines: (control & 15) + 1, offset: control & 15, dli: !!(control & 128), holey: (control >> 5) & 3, list: high * 256 + low, objects: [] };
        let cursor = zone.list, terminated = false;
        for (let o = 0; o < 64; o++) {
            const descriptor = read(cursor + 1);
            if (descriptor < 0) return { zones: [...zones,zone], incomplete: true, reason: 'Display list contains unavailable bytes' };
            if ((descriptor & 0x5f) === 0) { terminated = true; break; }
            const extended = (descriptor & 31) === 0, count = extended ? 5 : 4;
            const header = Array.from({length:count},(_,b)=>read(cursor+b));
            if (header.some(b=>b<0)) return { zones:[...zones,zone], incomplete:true, reason:'Object header contains unavailable bytes' };
            if (extended) writeMode = !!(descriptor & 128);
            const paletteWidth = header[extended ? 3 : 1], readMode = registers[28] & 3;
            const mode = writeMode === null || readMode === 1 ? null : readMode === 2 ? (writeMode ? '320B':'320C') : readMode === 3 ? (writeMode ? '320D':'320A') : (writeMode ? '160B':'160A');
            zone.objects.push({ header:cursor, graphics:header[0]+header[2]*256, width:32-(paletteWidth&31), palette:paletteWidth>>5, x:header[extended?4:3], indirect:extended && !!(descriptor&32), writeMode, mode });
            cursor = (cursor + count) & 65535;
        }
        zones.push(zone); scanline += zone.lines;
        if (!terminated) return { zones, incomplete:true, reason:'Object count bound reached without a terminator' };
    }
    return { zones, incomplete:scanline<lines, reason:scanline<lines?'Zone count bound reached':'Snapshot only: raster writes and inherited write mode may be unavailable' };
}
const hex = (value,width=4) => value.toString(16).toUpperCase().padStart(width,'0');
const css = 'tool border border-night-700';
export class MariaMemoryView {
    constructor(host, kind, settings, dotnet) {
        this.host=host;this.kind=kind;this.settings=settings;this.dotnet=dotnet;
        this.unsubscribe=snapshots.subscribe(()=>this.render());this.render();
    }
    update(settings) { this.settings=settings;this.render(); }
    message(text) { const p=document.createElement('p');p.className='p-4 text-night-300';p.textContent=text;this.host.append(p); }
    read(address) { return address<0||address>65535 ? -1 : snapshots.current[address]; }
    render() {
        this.host.replaceChildren();
        if (!snapshots.current) { this.message('No browser snapshot available. Take Snapshot again.');return; }
        const metadata=snapshots.metadata;
        if (!metadata?.mariaPresent) { this.message('MARIA register latches are unavailable; no palette or DLL is inferred.');return; }
        if (this.kind==='graphics') this.graphics(metadata.registers);
        else if (this.kind==='dll') this.dll(metadata.registers);
        else this.palettes(metadata.registers);
    }
    graphics(registers) {
        const s=this.settings, width=pixelWidth(s.mode), scale=s.mode.startsWith('160')?2:1;
        if (s.address<0||s.address>65535||s.width<1||s.width>64||s.height<1||s.height>256||s.palette<0||s.palette>7||Math.abs(s.stride)>65535) { this.message('Invalid graphics bounds');return; }
        const canvas=document.createElement('canvas');canvas.width=s.width*width*scale;canvas.height=s.height;canvas.className='pixelated m-4 border border-night-700';canvas.style.width=(canvas.width*2)+'px';canvas.style.height=(canvas.height*2)+'px';
        const context=canvas.getContext('2d'), image=context.createImageData(canvas.width,canvas.height);let unavailable=0;
        for(let y=0;y<s.height;y++)for(let b=0;b<s.width;b++) {
            const data=this.read(s.address+y*s.stride+b);if(data<0)unavailable++;
            for(let x=0;x<width*scale;x++) {
                const index=data<0?0:registerIndex(data,Math.floor(x/scale),s.palette,s.mode);
                const color=(index&3)===0?registers[0]:registers[index];
                const rgb=data<0?((x+y)&1?[85,85,85]:[35,35,35]):approximateRgb((registers[28]&128)?color&15:color);
                const at=(y*canvas.width+b*width*scale+x)*4;image.data.set([...rgb,255],at);
            }
        }
        context.putImageData(image,0,0);this.host.append(canvas);
        this.message(`$${hex(s.address)} · ${s.mode} · ${unavailable} unavailable bytes (--), shown with a gray hatch · approximate palette`);
        if(unavailable){const pre=document.createElement('pre');pre.className='mx-4 font-mono text-xs text-night-300';pre.textContent=Array.from({length:s.height},(_,y)=>Array.from({length:s.width},(_,b)=>this.read(s.address+y*s.stride+b)<0?'--':hex(this.read(s.address+y*s.stride+b),2)).join(' ')).join('\n');this.host.append(pre);}
    }
    dll(registers) {
        let report;try{report=inspectDll(snapshots.current,registers,this.settings.address,this.settings.lines);}catch(error){this.message(error.message);return;}
        for(const zone of report.zones) {
            const section=document.createElement('section');section.className='m-3 rounded border border-night-700 p-3 text-xs text-night-200';
            const title=document.createElement('p');title.className='mb-2 font-mono text-chip-300';title.textContent=`DLL $${hex(zone.pointer)} · lines ${zone.start}–${zone.start+zone.lines-1} · offset ${zone.offset} · DLI ${zone.dli?'yes':'no'} · holey ${zone.holey} · DL $${hex(zone.list)}`;section.append(title);
            for(const object of zone.objects) {
                const row=document.createElement('div');row.className='mb-1 flex flex-wrap items-center gap-2';
                const link=document.createElement('button');link.className=css;link.textContent='$'+hex(object.graphics);link.title=object.indirect?'Raw character-code map address':'Raw graphics address';link.addEventListener('click',()=>this.dotnet.invokeMethodAsync('InspectAddress',object.graphics).catch(()=>{}));
                const text=document.createElement('span');text.textContent=`${object.indirect?'indirect':'direct'} · ${object.width} bytes · X=${object.x} · palette ${object.palette} · ${object.mode??'write/read mode not inferable'}`;row.append(link,text);section.append(row);
            }
            this.host.append(section);
        }
        this.message(report.reason + (report.incomplete?' · INCOMPLETE (-- denotes missing data)':''));
    }
    palettes(registers) {
        this.message(`Background $${hex(registers[0],2)} · palette approximation, not a measured NTSC/PAL palette`);
        for(let p=0;p<8;p++) {
            const row=document.createElement('div');row.className='m-3 flex items-center gap-3 rounded border border-night-700 p-3';
            const label=document.createElement('span');label.className='w-20 text-night-300';label.textContent='Palette '+p;row.append(label);
            for(let c=0;c<4;c++) {
                const value=registers[c===0?0:p*4+c], color=document.createElement('span');color.className='flex items-center gap-2 font-mono text-night-200';
                const swatch=document.createElement('span');swatch.className='h-6 w-6 rounded border border-night-600';swatch.style.background='rgb('+approximateRgb(value).join(',')+')';color.append(swatch,document.createTextNode('$'+hex(value,2)));row.append(color);
            }
            this.host.append(row);
        }
    }
    fromMaria() {
        const meta=snapshots.metadata;if(!meta?.mariaPresent)throw new Error('MARIA latches unavailable');
        const r=meta.registers,pointer=r[12]*256+r[16];
        if(this.kind==='dll')this.settings.address=pointer;
        if(this.kind==='graphics') {
            const zone=inspectDll(snapshots.current,r,pointer,this.settings.lines).zones.find(z=>z.objects.length), object=zone?.objects[0];
            if(!object?.mode)throw new Error('First object mode cannot be inferred from this snapshot');
            let address=object.graphics+zone.offset*256,width=object.width;
            if(object.indirect){const code=this.read(object.graphics);if(code<0)throw new Error('Character code unavailable');address=r[20]*256+code+zone.offset*256;width=(r[28]&16)?2:1;}
            Object.assign(this.settings,{address:address&65535,width,height:zone.lines,stride:-256,mode:object.mode,palette:object.palette});
        }
        this.render();return this.settings;
    }
    dispose() { this.unsubscribe();this.host.replaceChildren(); }
}
export function create(host,kind,settings,dotnet) { return new MariaMemoryView(host,kind,settings,dotnet); }
