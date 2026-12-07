export class RetroMonitor {
    constructor(element, dotnet) {
        this.element = element; this.dotnet = dotnet;
        this.key = e => {
            if (!["ArrowUp","ArrowDown","ArrowLeft","ArrowRight","ControlLeft","ControlRight","ShiftLeft","ShiftRight"].includes(e.code)) return;
            e.preventDefault(); dotnet.invokeMethodAsync("Key", e.code, e.type === "keydown").catch(() => {});
        };
        this.blur = () => dotnet.invokeMethodAsync("Release").catch(() => {});
        element.addEventListener("keydown", this.key); element.addEventListener("keyup", this.key); element.addEventListener("blur", this.blur);
        this.message = e => { if (e.origin === location.origin && (e.source === window.parent || e.source === window.opener) && e.data?.type === 'run') dotnet.invokeMethodAsync('LoadImage', e.data.base64).catch(() => {}); };
        const loadMessage = this.message;
        this.message = async e => {
            loadMessage(e);
            if (e.origin !== location.origin || (e.source !== window.parent && e.source !== window.opener)) return;
            if (e.data?.type === 'capture-screen') {
                try {
                    if (!this.presented) throw new Error('No frame presented yet');
                    e.source.postMessage({type:'capture-screen-result', id:e.data.id, bytes:this.element.toDataURL('image/png')}, location.origin);
                } catch { e.source.postMessage({type:'capture-screen-result', id:e.data.id, error:'No monitor frame available'}, location.origin); }
                return;
            }
            if (e.data?.type !== 'snapshot-ram') return;
            try { const bytes = await dotnet.invokeMethodAsync('SnapshotRam'); e.source.postMessage({type:'snapshot-ram-result', id:e.data.id, bytes}, location.origin); }
            catch { e.source.postMessage({type:'snapshot-ram-result', id:e.data.id, error:'Snapshot failed'}, location.origin); }
        };
        window.addEventListener('message', this.message);
        if (window.parent !== window) window.parent.postMessage({type:'ready'}, location.origin);
        if (window.opener) window.opener.postMessage({type:'ready'}, location.origin);
    }
    draw(bytes, width, height) {
        this.element.width = width; this.element.height = height;
        this.element.getContext("2d").putImageData(new ImageData(new Uint8ClampedArray(bytes), width, height), 0, 0);
        this.presented = true;
    }
    download(name, bytes, type) {
        const url = URL.createObjectURL(new Blob([bytes], {type}));
        const link = document.createElement("a"); link.href = url; link.download = name; link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    }
    confirmCorrection() { return confirm('Known ROM fingerprint requires SuperGame RAM. Apply the correction without changing the ROM file?'); }
    dispose() {
        window.removeEventListener('message', this.message);
        this.element.removeEventListener("keydown", this.key); this.element.removeEventListener("keyup", this.key); this.element.removeEventListener("blur", this.blur);
    }
}
export function create(element, dotnet, id) { return new RetroMonitor(id ? document.getElementById(id) : element, dotnet); }
