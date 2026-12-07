// Local Edge/CDP integration check of the published AOT site. No third-party Node packages.
import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs/promises';
import path from 'node:path';
import { spawn } from 'node:child_process';

const site = 'D:/Dev/BuildArtifacts/ThingVCS7800/web/wwwroot';
const output = 'D:/Dev/BuildArtifacts/logs';
const profile = `D:/Dev/BuildArtifacts/tmp/atari-edge-${Date.now()}`;
const demo = await fs.readFile('D:/Dev/BuildArtifacts/tmp/atari-browser-direct.bin');
await fs.mkdir(output, { recursive: true });
await fs.mkdir(profile, { recursive: true });
const report = { utc: new Date().toISOString(), mode: 'Edge headless, published AOT', passed: false, checks: [], exceptions: [], manualVisualComparison: false, audiblePlaybackValidated: false };
const mime = { '.html': 'text/html', '.js': 'text/javascript', '.json': 'application/json', '.wasm': 'application/wasm', '.css': 'text/css', '.svg': 'image/svg+xml', '.png': 'image/png', '.dat': 'application/octet-stream', '.blat': 'application/octet-stream' };
const server = http.createServer(async (request, response) => {
    try {
        const url = new URL(request.url, 'http://localhost');
        if (url.pathname === '/checks') {
            response.writeHead(200, { 'Content-Type': 'text/html' });
            response.end('<!doctype html><html><body style="margin:0"><iframe id="computer" src="/?embedded" allow="autoplay" style="border:0;width:100vw;height:100vh"></iframe></body></html>');
            return;
        }
        const file = path.resolve(site, '.' + decodeURIComponent(url.pathname === '/' ? '/index.html' : url.pathname));
        const relative = path.relative(site, file);
        if (relative.startsWith('..') || path.isAbsolute(relative)) {
            response.writeHead(403); response.end(); return;
        }
        const bytes = await fs.readFile(file);
        response.writeHead(200, { 'Content-Type': mime[path.extname(file)] ?? 'application/octet-stream', 'Cache-Control': 'no-store' });
        response.end(bytes);
    } catch {
        if (!response.headersSent) response.writeHead(404);
        response.end();
    }
});
await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
const base = `http://127.0.0.1:${server.address().port}`;
let edge, socket;
let id = 0;
const pending = new Map();
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
function command(method, params = {}) {
    const requestId = ++id;
    return new Promise((resolve, reject) => {
        const timer = setTimeout(() => { pending.delete(requestId); reject(new Error(`CDP timeout: ${method}`)); }, 65000);
        pending.set(requestId, { resolve, reject, timer });
        socket.send(JSON.stringify({ id: requestId, method, params }));
    });
}
async function evaluate(expression) {
    const result = await command('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
    if (result.exceptionDetails) throw new Error(JSON.stringify(result.exceptionDetails));
    return result.result.value;
}
function check(name, condition) {
    assert.ok(condition, name);
    report.checks.push(name);
    console.log(`PASS: ${name}`);
}
const exportsCode = `const frame = document.getElementById('computer'); const runtime = frame.contentWindow.getDotnetRuntime(0); const exports = await runtime.getAssemblyExports('ThingVCS7800.WebComputer.dll'); const computer = exports.ThingVCS7800.WebComputer.WebComputer;`;
try {
    edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', [
        '--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check',
        '--remote-debugging-port=0', `--user-data-dir=${profile}`, 'about:blank'
    ], { stdio: ['ignore', 'ignore', 'pipe'] });
    let browserLog = '';
    edge.stderr.on('data', data => { browserLog += data; });
    let port;
    for (let attempt = 0; attempt < 100; attempt++) {
        try { port = (await fs.readFile(path.join(profile, 'DevToolsActivePort'), 'utf8')).split('\n')[0]; break; }
        catch { await delay(100); }
    }
    assert.ok(port, 'Edge remote debugging started');
    const target = await (await fetch(`http://127.0.0.1:${port}/json/new?about:blank`, { method: 'PUT' })).json();
    socket = new WebSocket(target.webSocketDebuggerUrl);
    await new Promise((resolve, reject) => { socket.addEventListener('open', resolve, { once: true }); socket.addEventListener('error', reject, { once: true }); });
    socket.addEventListener('message', event => {
        const message = JSON.parse(event.data);
        if (message.method === 'Runtime.exceptionThrown') report.exceptions.push(message.params.exceptionDetails);
        if (!message.id || !pending.has(message.id)) return;
        const task = pending.get(message.id);
        pending.delete(message.id);
        clearTimeout(task.timer);
        if (message.error) task.reject(new Error(JSON.stringify(message.error)));
        else task.resolve(message.result);
    });
    await command('Runtime.enable');
    await command('Page.enable');
    await command('Page.addScriptToEvaluateOnNewDocument', { source: `if (window === window.top) { globalThis.__atariMessages = []; addEventListener('message', event => { if (event.origin === location.origin) __atariMessages.push(event.data); }); }` });
    await command('Page.navigate', { url: `${base}/checks` });
    const ready = await evaluate(`(async () => { for (let i = 0; i < 600; i++) { if (globalThis.__atariMessages?.some(message => message.type === 'ready')) return true; await new Promise(resolve => setTimeout(resolve, 100)); } return false; })()`);
    check('Published WASM boots and sends ready to same-origin parent', ready);
    await evaluate(`document.getElementById('computer').contentWindow.postMessage({ type: 'load', name: 'direct.bin', bytes: Uint8Array.from(atob('${demo.toString('base64')}'), c => c.charCodeAt(0)) }, location.origin)`);
    const loaded = await evaluate(`(async () => { for (let i = 0; i < 200; i++) { const status = __atariMessages.findLast(message => message.type === 'status'); if (status) return status.text; await new Promise(resolve => setTimeout(resolve, 100)); } return ''; })()`);
    check('Synthetic ROM loads through postMessage without error', loaded && !loaded.startsWith('Error:'));
    report.loadStatus = loaded;
    const drawn = await evaluate(`(async () => { ${exportsCode} for (let i = 0; i < 200; i++) { if (computer.FrameCount() >= 3) return true; await new Promise(resolve => setTimeout(resolve, 100)); } return false; })()`);
    check('Emulation advances at least three frames in browser', drawn);
    await evaluate(`document.getElementById('computer').contentDocument.querySelectorAll('button').forEach(button => { if (button.textContent === 'Pause emulation') button.click(); })`);
    await delay(200);
    const paused = await evaluate(`(async () => { ${exportsCode} const before = computer.FrameCount(); await new Promise(resolve => setTimeout(resolve, 200)); return { unchanged: before === computer.FrameCount(), status: computer.GetStatus() }; })()`);
    check('Actual Pause button stops browser machine', paused.unchanged && paused.status.includes('paused'));
    const frame = await evaluate(`(async () => { const canvas = document.getElementById('computer').contentDocument.querySelector('canvas'); const pixels = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height).data; const hash = await crypto.subtle.digest('SHA-256', pixels); return { width: canvas.width, height: canvas.height, hash: Array.from(new Uint8Array(hash), b => b.toString(16).padStart(2, '0')).join('').toUpperCase() }; })()`);
    check('Browser canvas matches existing direct-object RGBA golden', frame.width === 320 && frame.height === 242 && frame.hash === 'F13B729987C6CE5BF0BB31073E2A24FD50F2F47C7232B73C370FFEF019300CCA');
    report.frame = frame;
    await evaluate(`document.getElementById('computer').contentWindow.postMessage({ type: 'memory' }, location.origin)`);
    await delay(250);
    const memory = await evaluate(`(() => { const message = __atariMessages.findLast(message => message.type === 'memory'); return message ? { size: message.bytes.length, version: message.bytes[0] } : null; })()`);
    check('Memory protocol returns version 1 fixed-size payload', memory?.size === 131245 && memory.version === 1);
    await evaluate(`document.getElementById('computer').contentWindow.postMessage({ type: 'capture' }, location.origin)`);
    await delay(250);
    const capture = await evaluate(`(() => { const message = __atariMessages.findLast(message => message.type === 'capture'); return message ? { png: message.png?.startsWith('data:image/png;base64,'), width: message.width, height: message.height, registers: message.maria?.registers?.length } : null; })()`);
    check('Capture protocol returns PNG dimensions and MARIA registers', capture?.png && capture.width === 320 && capture.height === 242 && capture.registers === 32);
    const bounds = await evaluate(`(() => { const frame = document.getElementById('computer'); const canvas = frame.contentDocument.querySelector('canvas').getBoundingClientRect(); const outer = frame.getBoundingClientRect(); return { x: outer.x + canvas.x + 20, y: outer.y + canvas.y + 20 }; })()`);
    await command('Input.dispatchMouseEvent', { type: 'mousePressed', x: bounds.x, y: bounds.y, button: 'left', clickCount: 1 });
    await command('Input.dispatchMouseEvent', { type: 'mouseReleased', x: bounds.x, y: bounds.y, button: 'left', clickCount: 1 });
    const audio = await evaluate(`(async () => { for (let i = 0; i < 100; i++) { const text = document.getElementById('computer').contentDocument.getElementById('sound').textContent; if (text === 'Sound: on') return true; await new Promise(resolve => setTimeout(resolve, 100)); } return false; })()`);
    check('Gesture starts AudioContext and creates AudioWorklet', audio);
    const screenshot = await command('Page.captureScreenshot', { format: 'png' });
    await fs.writeFile(path.join(output, 'vcs7800-browser-headless.png'), Buffer.from(screenshot.data, 'base64'));
    check('No unhandled browser Runtime exceptions', report.exceptions.length === 0);
    report.passed = true;
    await fs.writeFile(path.join(output, 'vcs7800-edge-stderr.log'), browserLog);
} catch (error) {
    report.error = error.stack ?? String(error);
    console.error(report.error);
    process.exitCode = 1;
} finally {
    await fs.writeFile(path.join(output, 'vcs7800-browser-check.json'), JSON.stringify(report, null, 2));
    socket?.close();
    for (const task of pending.values()) clearTimeout(task.timer);
    if (edge) edge.kill();
    await new Promise(resolve => server.close(resolve));
}
