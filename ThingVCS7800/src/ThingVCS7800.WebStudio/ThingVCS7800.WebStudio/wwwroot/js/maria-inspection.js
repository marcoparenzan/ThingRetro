// Read-only inspection of detached snapshots. No address wrapping or speculative reads.
import { registerIndex, pixelWidth, approximateRgb } from './memory-maria.js';

export function readByte(memory, address) {
    if (!Number.isInteger(address) || address < 0 || address >= 65536) return null;
    const value = memory?.[address];
    return Number.isInteger(value) && value >= 0 && value <= 255 ? value : null;
}
function registersAvailable(metadata) {
    return metadata?.mariaPresent === true && metadata.registers?.length === 32 &&
        Array.from(metadata.registers).every(b => Number.isInteger(b) && b >= 0 && b <= 255);
}
export function paletteReport(metadata) {
    if (!registersAvailable(metadata)) return { available: false, reason: 'MARIA register latches unavailable' };
    const registers = Array.from(metadata.registers, (value, index) => ({ index, address: 0x20 + index, value }));
    const palettes = Array.from({ length: 8 }, (_, palette) => Array.from({ length: 4 }, (_, pen) => {
        const index = pen === 0 ? 0 : palette * 4 + pen;
        const value = metadata.registers[index];
        return { index, value, rgb: approximateRgb((metadata.registers[28] & 128) ? value & 15 : value) };
    }));
    return { available: true, registers, palettes };
}
export function decodeDisplayList(memory, address, registers, initialWriteMode = null, maxObjects = 64) {
    if (!Number.isInteger(address) || address < 0 || address > 65535 || !Number.isInteger(maxObjects) || maxObjects < 1 || maxObjects > 64)
        return { objects: [], incomplete: true, reason: 'Invalid display list bounds' };
    const objects = []; let cursor = address, writeMode = initialWriteMode;
    const stop = reason => ({ objects, incomplete: true, reason, writeMode });
    for (let count = 0; count < maxObjects; count++) {
        // A terminator is identified by its second byte; its first byte is not consumed by MARIA.
        const descriptor = readByte(memory, cursor + 1);
        if (descriptor === null) return stop('Display list descriptor unavailable or beyond address space');
        if ((descriptor & 0x5f) === 0) return { objects, incomplete: false, reason: 'Display list terminated', writeMode };
        const extended = (descriptor & 31) === 0, size = extended ? 5 : 4;
        const header = Array.from({ length: size }, (_, i) => readByte(memory, cursor + i));
        if (header.includes(null)) return stop('Object header unavailable or beyond address space');
        if (extended) writeMode = !!(descriptor & 128);
        const readMode = registers?.length === 32 ? registers[28] & 3 : null;
        const mode = writeMode === null || readMode === null || readMode === 1 ? null :
            readMode === 2 ? (writeMode ? '320B' : '320C') : readMode === 3 ? (writeMode ? '320D' : '320A') : (writeMode ? '160B' : '160A');
        const paletteWidth = header[extended ? 3 : 1];
        objects.push({ header: cursor, graphics: header[0] + header[2] * 256, width: 32 - (paletteWidth & 31),
            palette: paletteWidth >> 5, x: header[extended ? 4 : 3], indirect: extended && !!(descriptor & 32), mode, writeMode });
        cursor += size;
    }
    return stop('Object count bound reached without a terminator');
}
export function decodeDll(memory, metadata, address, lines = 242) {
    if (!registersAvailable(metadata)) return { zones: [], incomplete: true, reason: 'MARIA register latches unavailable' };
    if (address == null) address = metadata.registers[12] * 256 + metadata.registers[16];
    if (!Number.isInteger(address) || address < 0 || address > 65535 || !Number.isInteger(lines) || lines < 1 || lines > 312)
        return { zones: [], incomplete: true, reason: 'Invalid DLL bounds' };
    const zones = []; let scanline = 0, writeMode = null;
    // DLLs have no sentinel: decode only a caller-selected scanline budget, at most 312 zones.
    for (let z = 0; z < 312 && scanline < lines; z++) {
        const pointer = address + z * 3;
        const header = Array.from({ length: 3 }, (_, i) => readByte(memory, pointer + i));
        if (header.includes(null)) return { zones, incomplete: true, reason: 'DLL header unavailable or beyond address space' };
        const [control, high, low] = header;
        const report = decodeDisplayList(memory, high * 256 + low, metadata.registers, writeMode);
        const zone = { pointer, start: scanline, lines: (control & 15) + 1, offset: control & 15,
            dli: !!(control & 128), holey: (control >> 5) & 3, list: high * 256 + low, objects: report.objects };
        zones.push(zone); writeMode = report.writeMode;
        if (report.incomplete) return { zones, incomplete: true, reason: report.reason };
        scanline += zone.lines;
    }
    return { zones, incomplete: scanline < lines, reason: scanline < lines ? 'Zone count bound reached' : 'Scanline budget reached (DLL has no terminator)' };
}
export function graphicsReport(memory, metadata, options) {
    const { address, width, height, stride, mode, palette } = options;
    if (![address, width, height, stride, palette].every(Number.isInteger) || address < 0 || address > 65535 ||
        width < 1 || width > 64 || height < 1 || height > 256 || Math.abs(stride) > 65535 || palette < 0 || palette > 7)
        return { available: false, reason: 'Invalid graphics bounds' };
    let pixelsPerByte;
    try { pixelsPerByte = pixelWidth(mode); } catch { return { available: false, reason: 'Unknown MARIA mode' }; }
    const colors = paletteReport(metadata), rows = []; let unavailable = 0;
    for (let y = 0; y < height; y++) {
        const bytes = [];
        for (let x = 0; x < width; x++) {
            const at = address + y * stride + x, value = readByte(memory, at);
            if (value === null) unavailable++;
            const pixels = Array.from({ length: pixelsPerByte }, (_, pixel) => {
                if (value === null) return { index: null, value: null, rgb: null };
                const index = registerIndex(value, pixel, palette, mode);
                const colorIndex = (index & 3) === 0 ? 0 : index;
                const color = colors.available ? metadata.registers[colorIndex] : null;
                return { index: colorIndex, value: color, rgb: color === null ? null : approximateRgb((metadata.registers[28] & 128) ? color & 15 : color) };
            });
            bytes.push({ address: at, value, pixels });
        }
        rows.push(bytes);
    }
    return { available: true, rows, unavailable, colorsAvailable: colors.available, pixelsPerByte };
}
const hex = (value, width = 4) => value == null ? 'unavailable' : '$' + value.toString(16).toUpperCase().padStart(width, '0');
function line(host, text) { const p = document.createElement('p'); p.textContent = text; host.append(p); return p; }
function swatch(host, pixel, title) {
    const cell = document.createElement('span'); cell.className = 'inline-block h-5 w-5 border border-night-600 align-middle';
    cell.title = title; cell.setAttribute('aria-label', title);
    if (pixel.rgb) cell.style.backgroundColor = `rgb(${pixel.rgb.join(',')})`;
    else { cell.textContent = '?'; cell.className += ' text-center'; }
    host.append(cell);
}
export function renderInspection(host, kind, memory, metadata, options, offset, jump) {
    host.replaceChildren();
    if (!memory) { line(host, 'No snapshot available'); return; }
    if (kind === 'palettes') {
        const report = paletteReport(metadata);
        if (!report.available) { line(host, report.reason); return; }
        line(host, 'Captured MARIA latches — approximate colors, not live register reads. Pen 0 uses BACKGRND.');
        report.palettes.forEach((palette, index) => {
            const row = line(host, `Palette ${index}: `);
            palette.forEach((color, pen) => swatch(row, color, `Palette ${index} pen ${pen}: register ${hex(0x20 + color.index)} = ${hex(color.value, 2)}`));
        });
        const names = { 0: 'BACKGRND', 4: 'WSYNC latch', 8: 'MSTAT latch (not live status)', 12: 'DPPH', 16: 'DPPL', 20: 'CHARBASE', 24: 'OFFSET', 28: 'CTRL' };
        report.registers.forEach(reg => line(host, `${hex(reg.address)} ${names[reg.index] ?? `P${reg.index >> 2}C${reg.index & 3}`} = ${hex(reg.value, 2)}`));
        line(host, `CTRL: read mode ${metadata.registers[28] & 3}, CWIDTH ${metadata.registers[28] & 16 ? 2 : 1}, DMA ${(metadata.registers[28] >> 5) & 3}, color kill ${!!(metadata.registers[28] & 128)}`);
    } else if (kind === 'dll') {
        const report = decodeDll(memory, metadata, options.dllFromRegisters ? null : offset, options.lines);
        line(host, `${report.incomplete ? 'Incomplete: ' : ''}${report.reason}. Snapshot-only; raster changes and initial inherited write mode are unknown.`);
        report.zones.forEach(zone => {
            line(host, `${hex(zone.pointer)} lines ${zone.start}–${zone.start + zone.lines - 1}, offset ${zone.offset}, DLI ${zone.dli}, holey ${zone.holey}, DL ${hex(zone.list)}`);
            zone.objects.forEach(object => {
                const row = line(host, `  ${hex(object.header)}: ${object.indirect ? 'indirect codes' : 'direct graphics'} ${hex(object.graphics)}, ${object.width} bytes, P${object.palette}, X=${object.x}, ${object.mode ?? 'mode unavailable'}. `);
                const button = document.createElement('button'); button.className = 'tool border border-night-700'; button.textContent = 'Inspect bytes/pixels';
                button.addEventListener('click', () => {
                    const detail = document.createElement('div'); row.append(detail);
                    renderInspection(detail, 'graphics', memory, metadata,
                        { ...options, mode: object.mode ?? options.mode, palette: object.palette, width: object.width, height: 1, stride: object.width }, object.graphics);
                    button.disabled = true;
                }); row.append(button);
            });
        });
    } else {
        const report = graphicsReport(memory, metadata, { ...options, address: offset });
        if (!report.available) { line(host, report.reason); return; }
        line(host, `${options.mode}, P${options.palette}; ${report.unavailable} unavailable bytes. Raw byte/pixel inspection, not a DMA/frame reconstruction. ${report.colorsAvailable ? 'Approximate colors.' : 'MARIA colors unavailable; register indices only.'}`);
        report.rows.forEach(bytes => {
            const row = line(host, ''); row.className = 'font-mono whitespace-nowrap';
            bytes.forEach(byte => {
                const text = document.createElement('span'); text.textContent = `${hex(byte.address)}:${hex(byte.value, 2)} `; row.append(text);
                byte.pixels.forEach((pixel, x) => swatch(row, pixel, `Byte ${hex(byte.address)}, pixel ${x}: register ${hex(pixel.index === null ? null : 0x20 + pixel.index)}, color ${hex(pixel.value, 2)}`));
                row.append(document.createTextNode('  '));
            });
        });
    }
}
