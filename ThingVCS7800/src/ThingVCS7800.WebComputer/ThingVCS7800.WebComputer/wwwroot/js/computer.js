// Ported from Thing64 computer.js: animation, canvas, gesture-gated AudioWorklet and same-origin host messages.
// Atari controls/data only; one disposable controller owns each page's listeners and animation loop.
const arrowKeys = { ArrowUp: 1, ArrowDown: 2, ArrowLeft: 4, ArrowRight: 8, ControlLeft: 16, ControlRight: 16, ShiftLeft: 32, ShiftRight: 32 };
const keypadKeys = { Numpad8: 1, Numpad2: 2, Numpad4: 4, Numpad6: 8, Numpad7: 5, Numpad9: 9, Numpad1: 6, Numpad3: 10, Numpad0: 16, Numpad5: 16, NumpadDecimal: 32 };

export class ComputerController {
    constructor(canvasId) {
        this.canvas = document.getElementById(canvasId);
        this.context = this.canvas.getContext('2d');
        this.image = null;
        this.computer = null;
        this.running = false;
        this.disposed = false;
        this.listeners = new AbortController();
        this.keys = new Set();
        this.sources = ['arrows', 'none'];
        this.bits = [-1, -1];
        this.lastFrame = -1;
        this.last = 0;
        this.speedSamples = [];
        this.speedSince = 0;
        this.audio = null;
        this.speaker = null;
        this.audioStarting = null;
        this.audioWanted = this.setting('thingvcs7800.sound') !== 'off';
        this.host = window.parent !== window ? window.parent : window.opener;
    }

    setting(name, value) {
        try {
            if (value !== undefined) localStorage.setItem(name, value);
            return localStorage.getItem(name);
        } catch { return null; }
    }

    listen(element, event, action) {
        element.addEventListener(event, action, { signal: this.listeners.signal });
    }

    async start() {
        const runtime = globalThis.getDotnetRuntime(0);
        const exports = await runtime.getAssemblyExports('ThingVCS7800.WebComputer.dll');
        this.computer = exports.ThingVCS7800.WebComputer.WebComputer;
        this.computer.Start();
        for (let port = 1; port <= 2; port++) {
            const source = this.setting(`thingvcs7800.joystick.${port}`) ?? this.sources[port - 1];
            this.configureJoystick(port, source);
        }
        this.listen(this.canvas, 'keydown', event => {
            this.startAudio();
            if (arrowKeys[event.code] || keypadKeys[event.code]) {
                this.keys.add(event.code);
                this.updateControls();
                event.preventDefault();
            }
        });
        this.listen(this.canvas, 'keyup', event => {
            if (this.keys.delete(event.code)) {
                this.updateControls();
                event.preventDefault();
            }
        });
        this.listen(document, 'pointerdown', () => this.startAudio());
        this.listen(this.canvas, 'blur', () => this.releaseKeys());
        this.listen(window, 'blur', () => this.releaseKeys());
        this.listen(this.canvas, 'dragover', event => event.preventDefault());
        this.listen(this.canvas, 'drop', async event => {
            event.preventDefault();
            const file = event.dataTransfer.files[0];
            if (!file) return;
            if (file.size > 16 * 1024 * 1024 + 128) {
                this.report('Error: Cartridge exceeds 16 MiB.');
                return;
            }
            await this.load(file.name, new Uint8Array(await file.arrayBuffer()));
        });
        this.listen(window, 'message', event => this.message(event));
        const sound = document.getElementById('sound');
        if (sound) this.listen(sound, 'click', () => this.toggleSound());
        this.showSound();
        this.running = true;
        this.last = performance.now();
        this.paint();
        this.animation = requestAnimationFrame(now => this.tick(now));
        this.host?.postMessage({ type: 'ready' }, location.origin);
    }

    status() { return this.computer.GetStatus(); }

    report(text) {
        const status = document.querySelector('.status');
        if (status) status.textContent = text;
        this.host?.postMessage({ type: 'status', text }, location.origin);
        return text;
    }

    async load(name, bytes) {
        const data = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
        if (data.length > 16 * 1024 * 1024 + 128)
            return this.report('Error: Cartridge exceeds 16 MiB.');
        if (!/\.(a78|bin|rom)$/i.test(name))
            return this.report('Error: Choose an .a78, .bin or .rom cartridge.');
        const correction = this.computer.NeedsKnownCorrection(data);
        if (correction && !confirm('This recognized cartridge header omits RAM. Apply the known RAM correction? The file will not be modified.'))
            return this.report('Load cancelled; previous cartridge retained.');
        const result = this.computer.Load(name, data, correction);
        if (!result.startsWith('Error:')) {
            this.releaseKeys();
            this.lastFrame = -1;
            this.paint();
            this.clearSpeaker();
        }
        this.canvas.focus();
        this.startAudio();
        return this.report(result);
    }

    reset() {
        this.computer.Reset();
        this.releaseKeys();
        this.lastFrame = -1;
        this.paint();
        this.clearSpeaker();
        this.report(this.status());
    }

    pause(paused) {
        this.computer.Pause(paused);
        if (paused) this.releaseKeys();
        this.clearSpeaker();
        this.report(this.status());
    }

    tv(system) {
        this.computer.SetTvSystem(system);
        this.releaseKeys();
        this.lastFrame = -1;
        this.paint();
        this.clearSpeaker();
        this.report(this.status());
    }

    configureJoystick(port, source) {
        if (!['none', 'arrows', 'keypad', 'gamepad0', 'gamepad1', 'gamepad2', 'gamepad3'].includes(source)) source = 'none';
        this.sources[port - 1] = source;
        this.setting(`thingvcs7800.joystick.${port}`, source);
        const select = document.getElementById(`joystick-${port}`);
        if (select) select.value = source;
        this.bits[port - 1] = -1;
        this.updateControls();
    }

    releaseKeys() {
        this.keys.clear();
        this.computer.Joystick(1, 0);
        this.computer.Joystick(2, 0);
        this.computer.SetSwitch('pause', false);
        this.computer.SetSwitch('select', false);
        this.computer.SetSwitch('reset', false);
        this.bits = [0, 0];
    }

    updateControls() {
        const pads = navigator.getGamepads?.() ?? [];
        for (let port = 1; port <= 2; port++) {
            const source = this.sources[port - 1];
            let bits = 0;
            if (source === 'arrows' || source === 'keypad') {
                const map = source === 'arrows' ? arrowKeys : keypadKeys;
                for (const key of this.keys) bits |= map[key] ?? 0;
            } else if (source.startsWith('gamepad')) {
                const pad = pads[Number(source.slice(7))];
                if (pad) {
                    const x = pad.axes[0] ?? 0, y = pad.axes[1] ?? 0;
                    const pressed = i => pad.buttons[i]?.pressed;
                    if (y < -0.35 || pressed(12)) bits |= 1;
                    if (y > 0.35 || pressed(13)) bits |= 2;
                    if (x < -0.35 || pressed(14)) bits |= 4;
                    if (x > 0.35 || pressed(15)) bits |= 8;
                    if (pressed(0)) bits |= 16;
                    if (pressed(1)) bits |= 32;
                }
            }
            if (bits !== this.bits[port - 1]) {
                this.bits[port - 1] = bits;
                this.computer.Joystick(port, bits);
            }
        }
    }

    tick(now) {
        if (!this.running) return;
        this.updateControls();
        const speed = this.computer.Frame(Math.max(0, now - this.last));
        this.last = now;
        if (speed > 0) this.showSpeed(speed);
        this.paint();
        const samples = this.computer.TakeAudio();
        if (samples.length && this.audioWanted && this.audio?.state === 'running') {
            const pcm = new DataView(samples.buffer, samples.byteOffset, samples.byteLength);
            const block = new Float32Array(samples.length / 2);
            for (let i = 0; i < block.length; i++) block[i] = pcm.getInt16(i * 2, true) / 32768;
            this.speaker.port.postMessage(block, [block.buffer]);
        }
        this.animation = requestAnimationFrame(time => this.tick(time));
    }

    paint() {
        const frame = this.computer.FrameCount();
        const width = this.computer.Width(), height = this.computer.Height();
        if (this.lastFrame === frame && this.image?.width === width && this.image?.height === height) return;
        if (!this.image || this.image.width !== width || this.image.height !== height) {
            this.canvas.width = width;
            this.canvas.height = height;
            this.image = this.context.createImageData(width, height);
        }
        this.image.data.set(this.computer.FrameRgba());
        this.context.putImageData(this.image, 0, 0);
        this.lastFrame = frame;
    }

    showSpeed(speed) {
        this.speedSamples.push(speed);
        const now = performance.now();
        if (now - this.speedSince < 1000) return;
        this.speedSince = now;
        const average = this.speedSamples.reduce((sum, value) => sum + value, 0) / this.speedSamples.length;
        this.speedSamples = [];
        const element = document.getElementById('speed');
        if (element) element.textContent = `emulation capacity ${average.toFixed(2)}x real time`;
    }

    async startAudio() {
        if (!this.audioWanted || !this.computer || this.disposed) return;
        try {
            if (!this.audio) {
                this.audioStarting ??= (async () => {
                    const context = new AudioContext();
                    await context.audioWorklet.addModule(new URL('audio-worklet.js', import.meta.url));
                    if (this.disposed) {
                        await context.close();
                        return;
                    }
                    this.speaker = new AudioWorkletNode(context, 'thingvcs7800-speaker', { outputChannelCount: [2] });
                    this.speaker.connect(context.destination);
                    this.computer.EnableAudio(context.sampleRate);
                    context.addEventListener('statechange', () => this.showSound(), { signal: this.listeners.signal });
                    this.audio = context;
                })();
                await this.audioStarting;
            }
            if (this.audio.state === 'suspended') this.audio.resume().catch(() => {});
            this.showSound();
        } catch (error) {
            this.audioStarting = null;
            this.report(`Audio unavailable: ${error.message}`);
        }
    }

    async toggleSound() {
        this.audioWanted = !this.audioWanted;
        this.setting('thingvcs7800.sound', this.audioWanted ? 'on' : 'off');
        if (!this.audioWanted && this.audio) await this.audio.suspend();
        else await this.startAudio();
        this.showSound();
    }

    showSound() {
        const button = document.getElementById('sound');
        if (button) button.textContent = !this.audioWanted ? 'Sound: off' : this.audio?.state === 'running' ? 'Sound: on' : 'Sound: click screen';
    }

    clearSpeaker() {
        // The copied worklet has no reset command: disconnect its queue and replace the node.
        if (!this.audio || !this.speaker) return;
        this.speaker.disconnect();
        this.speaker.port.close();
        this.speaker = new AudioWorkletNode(this.audio, 'thingvcs7800-speaker', { outputChannelCount: [2] });
        this.speaker.connect(this.audio.destination);
    }

    async message(event) {
        if (event.origin !== location.origin || event.source !== this.host) return;
        const data = event.data;
        if (data?.type === 'load') {
            await this.load(data.name, data.bytes);
        } else if (data?.type === 'focus') {
            this.canvas.focus();
            this.startAudio();
        } else if (data?.type === 'memory') {
            event.source.postMessage({ type: 'memory', bytes: this.computer.CaptureMemory() }, location.origin);
        } else if (data?.type === 'capture') {
            this.paint();
            const registers = Array.from(this.computer.CaptureMaria());
            const maria = { registers, dpp: (registers[12] << 8) | registers[16] };
            event.source.postMessage({ type: 'capture', png: this.canvas.toDataURL('image/png'), width: this.canvas.width, height: this.canvas.height, maria }, location.origin);
        }
    }

    async dispose() {
        if (this.disposed) return;
        this.disposed = true;
        this.running = false;
        cancelAnimationFrame(this.animation);
        this.listeners.abort();
        this.releaseKeys();
        this.computer.Stop();
        if (this.audioStarting) await this.audioStarting.catch(() => {});
        this.speaker?.disconnect();
        this.speaker?.port.close();
        if (this.audio) await this.audio.close();
    }
}

export async function create(canvasId) {
    const controller = new ComputerController(canvasId);
    await controller.start();
    return controller;
}
