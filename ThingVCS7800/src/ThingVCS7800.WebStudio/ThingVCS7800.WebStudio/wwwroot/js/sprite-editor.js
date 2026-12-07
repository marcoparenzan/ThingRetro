export class SpriteEditor {
    constructor() { this.timers = []; }
    animate(animations) {
        this.dispose();
        for (const animation of animations) {
            let frame = 0;
            const image = document.getElementById(animation.id);
            if (!image || !animation.images.length) continue;
            image.src = animation.images[0];
            this.timers.push(setInterval(() => { frame = (frame + 1) % animation.images.length; image.src = animation.images[frame]; }, animation.speed * 20));
        }
    }
    async copy(data) {
        const blob = await (await fetch(data)).blob();
        await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
    }
    async paste() {
        for (const item of await navigator.clipboard.read()) {
            if (item.types.includes('image/png')) return new Uint8Array(await (await item.getType('image/png')).arrayBuffer());
        }
        throw new Error('Clipboard contains no PNG image');
    }
    dispose() { for (const timer of this.timers) clearInterval(timer); this.timers = []; }
}
export function create() { return new SpriteEditor(); }
