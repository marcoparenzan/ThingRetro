import test from 'node:test';
import assert from 'node:assert/strict';
import { StudioEditor } from '../../ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js/editor.js';
import { SnapshotStore, snapshots } from '../../ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js/memory-view.js';

function setup() {
    const messages = [], calls = [];
    const peer = { closed: false, postMessage: (data, origin) => messages.push({ data, origin }), close() { this.closed = true; }, focus() {} };
    globalThis.location = { origin: 'http://localhost:5078' };
    globalThis.window = { addEventListener() {}, removeEventListener() {}, open: () => peer };
    globalThis.document = { getElementById: () => ({ contentWindow: peer }) };
    globalThis.monaco = { editor: { create: () => ({ dispose() {} }) } };
    const editor = new StudioEditor({}, { invokeMethodAsync: async (...args) => { calls.push(args); } });
    return { editor, peer, messages, calls, event: data => ({ origin: location.origin, source: peer, data }) };
}

function payload() {
    const bytes = new Uint8Array(131245);
    bytes[0] = 1;
    bytes[1 + 0xc000] = 0x86;
    bytes[65537 + 0xc000] = 1;
    new DataView(bytes.buffer).setInt32(131241, -1, true);
    return bytes;
}

test('load waits for the expected ready peer and sends Uint8Array, not base64', () => {
    const { editor, peer, messages, event } = setup();
    editor.run('game.a78', new Uint8Array([1, 2, 3]));
    assert.equal(messages.length, 0);
    editor.receive({ origin: location.origin, source: {}, data: { type: 'ready' } });
    assert.equal(messages.length, 0);
    editor.receive(event({ type: 'ready' }));
    assert.equal(messages.length, 1);
    assert.equal(messages[0].data.type, 'load');
    assert.equal(messages[0].data.name, 'game.a78');
    assert.ok(messages[0].data.bytes instanceof Uint8Array);
    assert.deepEqual(Array.from(messages[0].data.bytes), [1, 2, 3]);
    assert.equal(messages[0].data.base64, undefined);
    editor.dispose();
});

test('status rejects foreign origins and same-origin unrelated windows', () => {
    const { editor, peer, calls, event } = setup();
    editor.receive({ origin: 'https://other.example', source: peer, data: { type: 'status', text: 'bad' } });
    editor.receive({ origin: location.origin, source: {}, data: { type: 'status', text: 'bad' } });
    assert.equal(calls.length, 0);
    editor.receive(event({ type: 'status', text: 'running' }));
    assert.deepEqual(calls, [['ComputerStatus', 'running']]);
    editor.dispose();
});

test('versioned memory stays in the browser and returns only its length', async () => {
    const { editor, messages, event } = setup();
    const request = editor.snapshotRam();
    assert.deepEqual(messages[0].data, { type: 'memory' });
    editor.receive(event({ type: 'memory', bytes: payload() }));
    assert.equal(await request, 65536);
    assert.equal(snapshots.current[0xc000], 0x86);
    assert.equal(snapshots.current[0x20], -1);
    editor.dispose();
});

test('capture resolves the PNG from the expected peer', async () => {
    const { editor, messages, event } = setup();
    const request = editor.captureScreen();
    assert.deepEqual(messages[0].data, { type: 'capture' });
    editor.receive(event({ type: 'capture', png: 'data:image/png;base64,AA==', width: 320, height: 242 }));
    assert.equal(await request, 'data:image/png;base64,AA==');
    editor.dispose();
});

test('five-second timeout uses the original-style publication diagnostic', async () => {
    const { editor } = setup();
    const originalSet = globalThis.setTimeout, originalClear = globalThis.clearTimeout;
    let expire, duration;
    globalThis.setTimeout = (callback, delay) => { expire = callback; duration = delay; return 1; };
    globalThis.clearTimeout = () => {};
    try {
        const request = editor.captureScreen();
        assert.equal(duration, 5000);
        expire();
        await assert.rejects(request, /does not answer the capture.*dotnet publish/);
        assert.equal(editor.requests.size, 0);
    } finally {
        globalThis.setTimeout = originalSet;
        globalThis.clearTimeout = originalClear;
        editor.dispose();
    }
});

test('malformed memory retains the previous snapshot', () => {
    const store = new SnapshotStore();
    store.setPayload(payload());
    const before = store.current;
    const broken = payload();
    broken[65537 + 0xc000] = 2;
    assert.throws(() => store.setPayload(broken), /validity mask/);
    assert.equal(store.current, before);
    broken[0] = 2;
    assert.throws(() => store.setPayload(broken), /version or size/);
});

test('turning the computer off cancels pending requests', async () => {
    const { editor } = setup();
    const request = editor.captureScreen();
    editor.stopComputer();
    await assert.rejects(request, /turned off/);
    assert.equal(editor.requests.size, 0);
    assert.equal(editor.pending, null);
    editor.dispose();
});
