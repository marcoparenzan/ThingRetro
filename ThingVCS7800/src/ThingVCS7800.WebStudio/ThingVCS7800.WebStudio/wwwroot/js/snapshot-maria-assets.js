// Pure, bounded extraction from detached memory (-1 means invalid), never emulated bus I/O.
import { decodeDll, readByte, paletteReport } from './maria-inspection.js';
import { snapshots } from './memory-view.js';

const base64 = bytes => btoa(String.fromCharCode(...bytes));
export function extractSnapshotAssets(memory, metadata, lines = 8) {
    const assets = [], messages = [
        'Snapshot-derived bytes and captured palette latches; no PNG conversion or quantization.',
        'Best effort only: midframe position, raster palette/CTRL writes, DMA timing, clipping and compositing cannot be known. Not a reconstructed screen.',
        'Supported: complete eight-row direct or expanded indirect objects, explicit/inferred single mode per zone, all six MARIA modes. Captured CHARBASE/CTRL are assumed constant across rows; raster uncertainty is not resolved. Holey DMA is skipped.'
    ];
    const note = text => { if (messages.length < 120) messages.push(text); };
    const result = () => {
        let report = messages.join('\n');
        if (report.length > 12000) report = report.slice(0, 12000) + '\nReport detail truncated at size bound.';
        else if (messages.length >= 120) report += '\nReport detail truncated at entry bound.';
        return { assets, report };
    };
    if (!memory || memory.length !== 65536 || !Number.isInteger(lines) || lines < 1 || lines > 312) {
        note('Skipped: malformed snapshot or invalid scanline budget (1–312).'); return result();
    }
    const colors = paletteReport(metadata);
    if (!colors.available) { note('Skipped: MARIA registers unavailable or malformed.'); return result(); }
    const dll = decodeDll(memory, metadata, null, lines);
    note(`DLL: ${dll.reason}; scanline budget ${lines}; bank ${Number.isInteger(metadata.bank) ? metadata.bank : 'unknown'}.`);
    // Do not export speculative objects from an unterminated/malformed list.
    if (dll.incomplete) { note('Skipped all objects: incomplete/unavailable DLL or display list.'); return result(); }
    const palettes = colors.palettes.map(p => base64(p.map(c => c.value)));
    let byteCount = 0, skipped = 0;
    for (const zone of dll.zones) {
        const modes = new Set(zone.objects.map(o => o.mode));
        for (const object of zone.objects) {
            const source = `DLL $${zone.pointer.toString(16)} object $${object.header.toString(16)}`;
            const cwidth = object.indirect && (metadata.registers[28] & 0x10) ? 2 : 1;
            const columns = object.width * cwidth;
            let reason = null;
            if (zone.holey) reason = 'holey DMA unsupported';
            else if (zone.lines !== 8 || zone.start + zone.lines > lines) reason = 'only complete eight-row zones representable as tiles';
            else if (modes.size !== 1) reason = 'mixed/unknown modes in zone unsupported';
            else if (!object.mode) reason = 'initial inherited write mode/read mode unavailable (raster uncertainty)';
            else if (columns > 32) reason = `unsupported expanded length ${columns} bytes per row (asset limit 32)`;
            else if (assets.length >= 16 || byteCount + columns * 8 > 4096) reason = 'output bound reached (16 assets / 4096 graphics bytes)';
            if (reason) { skipped++; note(`${source}: skipped — ${reason}.`); continue; }
            // Core Maria.RunDma: Fetch(graphics + index) is the un-offset map read.
            // CHARBASE is added to the raw code, NOT ORed or multiplied by CWIDTH.
            // The second CWIDTH byte is address + 1 (including a possible page carry).
            const codes = object.indirect ? Array.from({ length: object.width }, (_, i) => readByte(memory, object.graphics + i)) : null;
            if (codes?.includes(null)) {
                skipped++; note(`${source}: skipped — indirect map bytes unavailable or beyond address space (no wrapping/zero fill).`); continue;
            }
            const tiles = Array.from({ length: columns }, (_, x) =>
                Array.from({ length: 8 }, (_, y) => {
                    const address = codes === null ? object.graphics + (zone.offset - y) * 256 + x :
                        metadata.registers[20] * 256 + codes[Math.floor(x / cwidth)] + (zone.offset - y) * 256 + x % cwidth;
                    return readByte(memory, address);
                }));
            if (tiles.some(t => t.includes(null))) {
                skipped++; note(`${source}: skipped — graphics unavailable or beyond address space (no wrapping/zero fill).`); continue;
            }
            // Asset bytes preserve the MARIA read order (offset down to zero); no decoder/re-encoder loss.
            const asset = { version: 2, Mode: object.mode, Columns: columns,
                Colors: palettes[0], Palettes: palettes, ActivePalette: object.palette, Tiles: tiles.map(base64) };
            assets.push({ json: JSON.stringify(asset) }); byteCount += columns * 8;
            const provenance = object.indirect ? `indirect map $${object.graphics.toString(16)}, ${object.width} codes, CHARBASE $${metadata.registers[20].toString(16)}, CWIDTH${cwidth}; expanded to direct graphics` : `direct $${object.graphics.toString(16)}`;
            note(`${source}: exported asset ${assets.length}, ${object.mode}, ${columns} bytes × 8 rows, P${object.palette}, X=${object.x}; ${provenance}. Position is provenance only, not layout.`);
        }
    }
    note(`Exported ${assets.length} assets / ${byteCount} graphics bytes; skipped ${skipped} objects. Palette bytes are original latches (color-kill CTRL is not baked into them).`);
    return result();
}
// Only the bounded derived assets/report cross interop; raw snapshots stay in this document.
export function exportCurrent(lines = 8) { return extractSnapshotAssets(snapshots.current, snapshots.metadata, lines); }
