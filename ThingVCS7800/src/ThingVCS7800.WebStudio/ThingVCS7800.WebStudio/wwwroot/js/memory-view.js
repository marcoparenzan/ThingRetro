// Copied from Thing64 memory-view renderer; Atari uses a RAM-only snapshot.
// The snapshot has 65536 entries, with unavailable bytes represented by null.
// Navigation stays in the browser and does not access emulated registers.
// Shared within one Studio document, never on window; renderers remain per-instance.
export class SnapshotStore {
    constructor() { this.current = null; this.metadata = null; this.listeners = new Set(); }
    subscribe(listener) { this.listeners.add(listener); return () => this.listeners.delete(listener); }
    setPayload(payload) {
        const bytes = payload instanceof Uint8Array ? payload : new Uint8Array(payload ?? []);
        if (bytes.length !== 131245 || bytes[0] !== 1) throw new Error('Unknown Computer memory snapshot version or size');
        const data = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
        if ((bytes[131233] & ~7) !== 0 || data.getInt32(131241, true) < -1) throw new Error('Invalid Computer memory metadata');
        const ram = new Int16Array(65536);
        for (let address = 0; address < ram.length; address++) {
            const valid = bytes[65537 + address], value = bytes[1 + address];
            if (valid > 1 || (!valid && value !== 0)) throw new Error('Invalid Computer memory validity mask');
            ram[address] = valid ? value : -1;
        }
        // Commit only after complete validation; a rejected response retains the last snapshot.
        this.metadata = { registers: bytes.slice(131073, 131105), mariaPresent: (bytes[131233] & 2) !== 0, bank: data.getInt32(131241, true) };
        this.current = ram;
        for (const listener of this.listeners) listener(ram);
        return ram.length;
    }
    clear() { this.current = null; this.metadata = null; for (const listener of this.listeners) listener(null); }
}
export const snapshots = new SnapshotStore();

function createEngine() {
    const RAM = 65536;

    let snap = null, inspection = null;
    const views = new Set();

    // ---------------------------------------------------------------------------------------------------------- the snapshot

    function setSnapshot(bytes, metadata = null) {
        if ((!Array.isArray(bytes) && !(bytes instanceof Int16Array)) || bytes.length !== RAM) {
            snap = null;
            for (const view of views) view.snapshotChanged();
            return false;
        }
        const ram = Int16Array.from(bytes, b => Number.isInteger(b) && b >= 0 && b <= 255 ? b : -1);
        snap = { ram, sources: { ram }, metadata };
        for (const view of views) view.snapshotChanged();
        return true;
    }
    // Atari snapshots contain only known RAM bytes; I/O and ROM remain unavailable.
    function info() { return null; }

    // ------------------------------------------------------------------------------------------------------------- helpers

    const hex = (value, digits) => value.toString(16).toUpperCase().padStart(digits, '0');
    const escapeHtml = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;');

    function button(text, title, onclick) {
        const b = document.createElement('button');
        b.className = 'tool border border-night-700';
        b.textContent = text;
        b.title = title;
        b.addEventListener('click', onclick);
        return b;
    }

    function ascii(value) { return value >= 0x20 && value < 0x7F ? String.fromCharCode(value) : '·'; }


    // Do not decode Commodore ROM banking or read emulated I/O from a snapshot.
    function region(address) {
        return snap?.ram[address] >= 0 ? 'RAM   ' : 'N/A   ';
    }

    // Preserve the original dump navigation sizes and DOM layout.
    const kinds = {
        dump: { item: 'byte', row: o => o.bytesPerRow, step: () => 1, page: (o, v) => o.bytesPerRow * v.rows() },
    };

    const defaults = { source: 'ram', bytesPerRow: 16, characters: 'ascii' };

    class View {
        constructor(host, kind, options) {
            this.host = host;
            this.kind = kind;
            this.spec = kinds[kind];
            this.opts = { ...defaults, ...options };
            this.normalize();
            this.offset = options?.offset ?? 0;
            this.glyphs = new Map();          // the characters of a screen, drawn once for each code, color and mode
            this.pending = 0;
            this.build();
            views.add(this);
            this.redraw();
        }

        // ---- the pieces: a bar to move, the picture (or the dump) and a line of status
        build() {
            const host = this.host;
            host.innerHTML = '';
            host.className = (host.className + ' flex flex-col min-w-0 min-h-0').trim();

            this.bar = document.createElement('div');
            this.bar.className = 'flex shrink-0 flex-wrap items-center gap-1 border-b border-night-800 px-3 py-1.5';
            this.label = document.createElement('span');
            this.label.className = 'mr-1 font-mono text-chip-300';
            this.bar.append(this.label);
            const step = (name, title, amount) => this.bar.append(button(name, title, () => this.move(amount())));
            step('⏮', 'A page back', () => -this.page());
            step('▲ row', 'A row back', () => -this.row());
            if (this.spec.item !== 'byte') step('◀ ' + this.spec.item, 'One ' + this.spec.item + ' back', () => -this.step());
            step('-1', 'One byte back', () => -1);
            step('+1', 'One byte on', () => 1);
            if (this.spec.item !== 'byte') step(this.spec.item + ' ▶', 'One ' + this.spec.item + ' on', () => this.step());
            step('▼ row', 'A row on', () => this.row());
            step('⏭', 'A page on', () => this.page());
            this.slider = document.createElement('input');
            this.slider.type = 'range';
            this.slider.min = 0;
            this.slider.step = 1;
            this.slider.className = 'ml-2 min-w-40 flex-1';
            this.slider.title = 'Anywhere in the memory';
            this.slider.addEventListener('input', () => { this.offset = +this.slider.value; this.redraw(); });
            this.bar.append(this.slider);
            const form = document.createElement('form');
            form.className = 'flex items-center gap-1';
            this.address = document.createElement('input');
            this.address.className = 'field w-24 py-0.5 font-mono';
            this.address.placeholder = '$2000';
            this.address.title = 'An address: $hex, a number, or +n / -n from here';
            const go = document.createElement('button');
            go.className = 'rounded border border-night-600 px-2 py-0.5';
            go.textContent = 'Go';
            form.append(this.address, go);
            form.addEventListener('submit', e => { e.preventDefault(); this.goTo(this.address.value); });
            this.bar.append(form);

            this.body = document.createElement('div');
            this.body.className = 'min-h-0 flex-1 overflow-auto p-3 outline-none';
            this.body.tabIndex = -1;
            this.body.addEventListener('wheel', e => { e.preventDefault(); this.move(e.deltaY > 0 ? this.row() : -this.row()); }, { passive: false });
            this.body.addEventListener('keydown', e => this.key(e));
            this.body.addEventListener('click', () => this.body.focus());

            this.status = document.createElement('div');
            this.status.className = 'shrink-0 border-t border-night-800 px-3 py-1 text-night-300';
            this.status.textContent = ' ';


                this.text = document.createElement('div');
                this.text.className = 'font-mono text-[13px] leading-6 whitespace-pre';
                this.text.addEventListener('click', e => {
                    const row = e.target.closest('[data-address]');
                    if (row) { this.offset = +row.dataset.address; this.redraw(); }
                });
                this.body.append(this.text);
            host.append(this.bar, this.body, this.status);
            // A viewer in a tab that was hidden gets its size when it is shown (and the window can change): the rows in view follow it
            this.resizer = new ResizeObserver(() => this.redraw());
            this.resizer.observe(this.body);
        }

        dispose() { views.delete(this); this.resizer?.disconnect(); cancelAnimationFrame(this.pending); this.host.innerHTML = ''; }

        // ---- settings and snapshot
        update(options) {
            Object.assign(this.opts, options);
            this.normalize();
            if (options && 'offset' in options) this.offset = options.offset;
            this.glyphs.clear();
            this.redraw();
        }

        normalize() {
            const n = Number(this.opts.bytesPerRow);
            this.opts.bytesPerRow = Number.isFinite(n) ? Math.max(1, Math.min(64, Math.trunc(n))) : 16;
        }

        snapshotChanged() { this.glyphs.clear(); this.redraw(); }

        get source() { return snap?.sources[this.opts.source] ?? snap?.sources.ram; }
        get size() { return this.source?.length ?? RAM; }
        rows() { return Math.max(4, Math.floor(this.body.clientHeight / 24)); }
        row() { return this.spec.row(this.opts, this); }
        step() { return this.spec.step(this.opts, this); }
        page() { return this.spec.page(this.opts, this); }

        // ---- moving
        move(delta) { this.offset = (this.offset + delta) & (this.size - 1); this.redraw(); }

        goTo(text) {
            text = text.trim().replace(/_/g, '');
            let value;
            if (/^[+-]\d+$/.test(text)) value = this.offset + parseInt(text, 10);
            else if (text.startsWith('$')) value = parseInt(text.slice(1), 16);
            else if (/^0x/i.test(text)) value = parseInt(text.slice(2), 16);
            else value = parseInt(text, 10);
            if (Number.isNaN(value) || value < 0 || value >= this.size) { this.say(`${text} is not an address from 0 to $${hex(this.size - 1, 4)}`); return; }
            this.offset = value;
            this.redraw();
        }

        key(e) {
            const moves = { ArrowUp: () => this.move(-this.row()), ArrowDown: () => this.move(this.row()),
                ArrowLeft: () => this.move(e.shiftKey ? -this.step() : -1), ArrowRight: () => this.move(e.shiftKey ? this.step() : 1),
                PageUp: () => this.move(-this.page()), PageDown: () => this.move(this.page()),
                Home: () => { this.offset = 0; this.redraw(); }, End: () => { this.offset = this.size - 1; this.redraw(); } };
            if (moves[e.key]) { e.preventDefault(); moves[e.key](); }
        }

        say(text) { this.status.textContent = text || ' '; }

        // ---- drawing, at most once for each frame of the browser
        redraw() {
            if (this.pending) return;
            this.pending = requestAnimationFrame(() => {
                this.pending = 0;
                try { this.draw(); } catch (e) { this.say('Cannot draw: ' + e.message); console.error(e); }
            });
        }

        draw() {
            this.offset &= this.size - 1;
            this.label.textContent = '$' + hex(this.offset, 4);
            this.slider.max = this.size - 1;
            this.slider.value = this.offset;
            if (!snap) { this.text.replaceChildren(); this.text.textContent = 'No snapshot available'; this.say('Unavailable data; take Snapshot again'); return; }
            if (this.opts.inspection && this.opts.inspection !== 'bytes') {
                if (!inspection) { this.text.textContent = 'Loading MARIA inspection'; return; }
                this.text.className = 'font-mono text-[13px] leading-6';
                inspection.renderInspection(this.text, this.opts.inspection, this.source, snap.metadata, this.opts, this.offset);
                this.say('Read-only captured data; no live I/O. Navigation selects the starting address.');
            } else {
                this.text.className = 'font-mono text-[13px] leading-6 whitespace-pre';
                this.drawDump();
                this.say('Unavailable bytes: ··');
            }
        }

        // ---- the dump: only the rows in view are made
        drawDump() {
            const o = this.opts, source = this.source, mask = source.length - 1, cpu = o.source === 'cpu';
            const html = [];
            for (let r = 0, rows = this.rows(); r < rows; r++) {
                const address = (this.offset + r * o.bytesPerRow) & mask;
                let bytes = '', chars = '';
                for (let i = 0; i < o.bytesPerRow; i++) {
                    const value = source[(address + i) & mask];
                    if (i > 0) bytes += i % 8 === 0 ? '  ' : ' ';
                    bytes += value < 0 ? '··' : hex(value, 2);
                    const known = value >= 0;
                    const glyph = known ? ascii(value) : '·';
                    chars += escapeHtml(glyph);
                }
                const tag = cpu ? `<span class="w-16 inline-block text-night-500">${region(address)}</span>` : '';
                html.push(`<div class="cursor-pointer rounded-sm hover:bg-night-800" data-address="${address}"><span class="inline-block w-14 text-night-400">$${hex(address, 4)}</span>${tag}<span>${bytes}</span><span class="ml-3 border-l border-night-800 pl-3">${chars}</span></div>`);
            }
            this.text.innerHTML = html.join('');
        }

        copyBytes() {
            if (!this.source) return { text: '', message: 'No snapshot available; nothing copied' };
            if (this.opts.inspection && this.opts.inspection !== 'bytes') return { text: '', message: 'Select Bytes to copy .byte data' };
            const o = this.opts, source = this.source, mask = source.length - 1;
            const lines = [];
            for (let i = 0; i < this.rows() * o.bytesPerRow; i++)
                if (source[(this.offset + i) & mask] < 0) return { text: '', message: 'Selection contains unavailable bytes; nothing copied' };
            for (let r = 0, rows = this.rows(); r < rows; r++) {
                const address = (this.offset + r * o.bytesPerRow) & mask;
                const values = Array.from({ length: o.bytesPerRow }, (_, i) => '$' + hex(Math.max(0, source[(address + i) & mask]), 2));
                lines.push(`            .byte ${values.join(',')} ; $${hex(address, 4)}`);
            }
            return { text: lines.join('\n') + '\n', message: `${this.rows() * o.bytesPerRow} bytes copied` };
        }

    }

    // ------------------------------------------------------------------------------------------------------------------ API

    const mounted = new WeakMap();

    return {
        setSnapshot,
        setInspection(module) { inspection = module; for (const view of views) view.redraw(); },
        info,
        hasSnapshot: () => snap !== null,
        mount(host, kind, options) {
            if (kind !== 'dump') throw new Error('Only the Atari RAM byte dump is supported');
            mounted.get(host)?.dispose();
            const view = new View(host, kind, options);
            mounted.set(host, view);
        },
        update(host, options) { mounted.get(host)?.update(options); },
        dispose(host) { mounted.get(host)?.dispose(); mounted.delete(host); },
        // Copies the bytes in view as .byte lines, or unavailable bytes as an explicit refusal, and tells what was copied
        async copy(host, what) {
            const view = mounted.get(host);
            if (!view) return '';
            const { text, message } = view.copyBytes();
            if (!text) return message;
            try { await navigator.clipboard.writeText(text); } catch { return 'Clipboard unavailable'; }
            return message;
        },
        offset: host => mounted.get(host)?.offset ?? 0,
    };
}

export class MemoryDumpRenderer {
    constructor(host, options, snapshot) {
        this.host = host;
        this.engine = createEngine();
        this.engine.setSnapshot(snapshot ?? snapshots.current, snapshot ? null : snapshots.metadata);
        this.engine.mount(host, 'dump', options);
        this.unsubscribe = snapshots.subscribe(value => this.engine.setSnapshot(value, snapshots.metadata));
        // Lazy loading keeps the standalone SnapshotStore contract free of renderer dependencies.
        this.ready = import('./maria-inspection.js').then(module => { if (this.host) this.engine.setInspection(module); })
            .catch(() => { if (this.host) this.engine.setInspection({ renderInspection: host => { host.textContent = 'MARIA inspection module unavailable'; } }); });
    }
    update(options, snapshot) { this.engine.setSnapshot(snapshot ?? snapshots.current, snapshot ? null : snapshots.metadata); this.engine.update(this.host, options); }
    copy(what) { return this.engine.copy(this.host, what); }
    dispose() { this.unsubscribe(); this.engine.dispose(this.host); this.host = null; }
}
export function create(host, options, snapshot) { return new MemoryDumpRenderer(host, options, snapshot); }