using System.Diagnostics;

namespace ThingVCS7800.Web.Tests;

public sealed class MemoryDumpInspectionJavaScriptTests
{
    [NodeFact]
    public async Task ValidMaskBoundsPalettesPixelsAndRendererMarkup()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Thing64", "src"))) directory = directory.Parent;
        string root = directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found");
        string source = Path.Combine(root, "ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js");
        string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            foreach (string name in new[] { "memory-view", "memory-maria", "maria-inspection" })
            {
                string content = File.ReadAllText(Path.Combine(source, name + ".js"));
                foreach (string dependency in new[] { "memory-view", "memory-maria", "maria-inspection" })
                    content = content.Replace($"'./{dependency}.js'", $"'./{dependency}.mjs'");
                File.WriteAllText(Path.Combine(temp, name + ".mjs"), content);
            }
            File.WriteAllText(Path.Combine(temp, "test.mjs"), """
                import assert from 'node:assert/strict';
                import { readByte, paletteReport, decodeDll, decodeDisplayList, graphicsReport, renderInspection } from './maria-inspection.mjs';
                import { SnapshotStore, MemoryDumpRenderer, snapshots } from './memory-view.mjs';
                const memory = new Int16Array(65536); memory.fill(-1);
                const registers = new Uint8Array(32); registers[0] = 0x0f; registers[1] = 0x86;
                registers[12] = 0xc1; registers[16] = 0; registers[28] = 0x40;
                const meta = { mariaPresent: true, registers };
                assert.equal(readByte(memory, 0), null); assert.equal(readByte(memory, 65536), null);
                assert.equal(readByte(memory, -1), null); assert.equal(readByte(memory, NaN), null);
                assert.equal(readByte([], 1), null); assert.equal(readByte([256], 0), null);
                assert.equal(readByte([0], 0), 0);
                memory.set([0x87, 0xc4, 0], 0xc100);
                memory.set([0, 0x40, 0xd0, 0x3f, 12, 0, 0], 0xc400);
                let dll = decodeDll(memory, meta, null, 8);
                assert.equal(dll.incomplete, false); assert.equal(dll.zones.length, 1);
                assert.equal(dll.zones[0].dli, true); assert.equal(dll.zones[0].offset, 7);
                assert.equal(dll.zones[0].objects[0].mode, '160A'); assert.equal(dll.zones[0].objects[0].graphics, 0xd000);
                assert.equal(decodeDll(memory, null, 0xc100, 8).incomplete, true);
                memory[0xc402] = -1; assert.match(decodeDll(memory, meta, null, 8).reason, /header unavailable/);
                assert.match(decodeDll(memory, meta, 65535, 8).reason, /address space/);
                assert.match(decodeDll(memory, meta, 0, 313).reason, /bounds/);
                assert.match(decodeDll(memory, meta, NaN, 8).reason, /bounds/);
                memory.fill(0);
                for (let i = 0; i < 64; i++) memory[0x4001 + i * 4] = 0x1f;
                assert.match(decodeDisplayList(memory, 0x4000, registers).reason, /count bound/);
                assert.equal(decodeDisplayList(memory, 0x4000, registers).objects.length, 64);
                memory[65535] = 0x1f;
                assert.match(decodeDisplayList(memory, 65534, registers).reason, /address space/);
                assert.match(decodeDisplayList(memory, 0, registers, null, Infinity).reason, /bounds/);
                // DLL has no terminator. Every zero-offset entry consumes one scanline, even when repeated.
                for (let i = 0; i < 312; i++) memory.set([0, 0x20, 0], 0x1000 + i * 3);
                dll = decodeDll(memory, meta, 0x1000, 312);
                assert.equal(dll.zones.length, 312); assert.equal(dll.incomplete, false);
                assert.match(dll.reason, /budget/);
                assert.equal(decodeDisplayList(memory, 0x4000, registers).objects[0].mode, null);
                const colors = paletteReport(meta);
                assert.equal(colors.palettes.length, 8); assert.equal(colors.registers.length, 32);
                for (const palette of colors.palettes) assert.deepEqual(palette[0].rgb, [255,255,255]);
                assert.equal(colors.palettes[0][1].value, 0x86);
                assert.equal(paletteReport({mariaPresent:false, registers}).available, false);
                assert.equal(paletteReport({mariaPresent:true, registers:[]}).available, false);
                registers[28] |= 128; assert.deepEqual(paletteReport(meta).palettes[0][1].rgb, [102,102,102]); registers[28] &= 127;
                memory.fill(-1); memory[0xd000] = 0x40; memory[0xd001] = 0;
                const options = { address:0xd000, width:2, height:2, stride:256, palette:0, mode:'160A', lines:8, dllFromRegisters:false };
                let graphics = graphicsReport(memory, meta, options);
                assert.equal(graphics.unavailable, 2); assert.equal(graphics.rows[0][0].pixels[0].index, 1);
                assert.equal(graphics.rows[0][1].pixels[0].index, 0); assert.equal(graphics.rows[1][0].pixels[0].index, null);
                graphics = graphicsReport(memory, null, options);
                assert.equal(graphics.colorsAvailable, false); assert.equal(graphics.rows[0][0].pixels[0].index, 1);
                assert.equal(graphics.rows[0][0].pixels[0].rgb, null);
                assert.equal(graphicsReport(memory, meta, {...options,width:Infinity}).available, false);
                assert.equal(graphicsReport(memory, meta, {...options,height:NaN}).available, false);
                assert.equal(graphicsReport(memory, meta, {...options,mode:'bad'}).available, false);
                for(const mode of ['160A','160B','320A','320B','320C','320D']) assert.equal(graphicsReport(memory,meta,{...options,mode}).available,true);
                assert.equal(graphicsReport(memory,meta,{...options,address:65535,stride:1}).unavailable,4);
                // A small DOM contract double exercises text/swatch output; this is not browser acceptance.
                class Element {
                    constructor(tag) { this.tag=tag; this.children=[]; this.style={}; this.dataset={}; this.attrs={}; this.listeners={}; this.clientHeight=96; this.className=''; this.textContent=''; }
                    append(...children){ this.children.push(...children); }
                    replaceChildren(...children){ this.children=children; this.textContent=''; }
                    setAttribute(name,value){this.attrs[name]=value;}
                    addEventListener(name,callback){this.listeners[name]=callback;}
                    get innerHTML(){return this.textContent;}
                    set innerHTML(value){this.children=[];this.textContent=value;}
                }
                globalThis.document={createElement:tag=>new Element(tag),createTextNode:text=>({textContent:text,children:[]})};
                const flatten=node=>node.textContent+' '+node.children.map(flatten).join(' ');
                const collect=node=>[node,...node.children.flatMap(collect)];
                const host = new Element('div');
                renderInspection(host,'palettes',memory,meta,options,0);
                assert.match(flatten(host),/BACKGRND/); assert.match(flatten(host),/DPPH/);
                assert.equal(collect(host).filter(e=>e.tag==='span').length,32);
                assert.equal(collect(host).find(e=>e.tag==='span').style.backgroundColor,'rgb(255,255,255)');
                renderInspection(host,'palettes',memory,null,options,0); assert.match(flatten(host),/unavailable/);
                renderInspection(host,'graphics',memory,meta,options,0xd000); assert.match(flatten(host),/2 unavailable bytes/);
                assert.equal(collect(host).filter(e=>e.tag==='span'&&e.textContent==='?').length,8);
                renderInspection(host,'dll',memory,meta,options,65535); assert.match(flatten(host),/Incomplete/);
                const payload = new Uint8Array(131245); payload[0]=1; payload[131233]=2; payload.set(registers,131073);
                payload.fill(255,131241); payload[1+0xd000]=0x40; payload[65537+0xd000]=1;
                const store=new SnapshotStore(); store.setPayload(payload);
                assert.equal(readByte(store.current,0xd000),0x40); assert.equal(readByte(store.current,0xd001),null);
                payload[1+0xd001]=1; assert.throws(()=>store.setPayload(payload));
                // Clearing a browser snapshot must clear mounted content rather than leave stale bytes.
                globalThis.ResizeObserver=class {observe(){} disconnect(){}};
                let frames=[]; globalThis.requestAnimationFrame=cb=>{frames.push(cb);return frames.length;}; globalThis.cancelAnimationFrame=()=>{};
                const flush=()=>{const pending=frames;frames=[];pending.forEach(cb=>cb());};
                payload[1+0xd001]=0; snapshots.setPayload(payload);
                const mount=new Element('div'),renderer=new MemoryDumpRenderer(mount,{inspection:'palettes',bytesPerRow:16});
                await renderer.ready; flush(); assert.match(flatten(mount),/BACKGRND/);
                snapshots.clear(); flush(); assert.match(flatten(mount),/No snapshot available/); assert.doesNotMatch(flatten(mount),/BACKGRND/);
                assert.match(await renderer.copy('bytes'),/No snapshot available/); renderer.dispose();
                console.log('Read-only MARIA inspection, bounded decoding, palettes, pixels, validity and DOM contracts passed');
                """);
            using var process = Process.Start(new ProcessStartInfo(NodeFactAttribute.Node!)
            {
                WorkingDirectory = temp, UseShellExecute = false, RedirectStandardOutput = true,
                RedirectStandardError = true, ArgumentList = { "test.mjs" }
            })!;
            Task<string> output = process.StandardOutput.ReadToEndAsync(), error = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(timeout.Token);
            Assert.True(process.ExitCode == 0, await output + "\n" + await error);
        }
        finally { Directory.Delete(temp, true); }
    }
}
