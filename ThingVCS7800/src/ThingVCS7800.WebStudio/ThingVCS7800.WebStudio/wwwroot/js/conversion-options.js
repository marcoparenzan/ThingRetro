// Browser-only dialog behaviour. Cancellation returns null; C# independently validates limits.
export class ConversionOptionsDialog {
    constructor(ask = (message, initial) => prompt(message, initial), report = message => alert(message)) {
        this.ask = ask; this.report = report;
    }
    choose() {
        let initial = '0, 1, none, fixed';
        for (;;) {
            const value = this.ask('MARIA advanced conversion: brightness (-255…255 integer), contrast (0…4), dithering (none / FloydSteinberg), palette (fixed / approximate). Enter four comma-separated choices. Defaults preserve existing output; Cancel writes nothing.', initial);
            if (value === null) return null;
            const parts = value.split(',').map(p => p.trim().toLowerCase());
            const brightness = Number(parts[0]), contrast = Number(parts[1]);
            if (parts.length === 4 && parts[0] !== '' && parts[1] !== '' && Number.isInteger(brightness) && brightness >= -255 && brightness <= 255 && Number.isFinite(contrast) && contrast >= 0 && contrast <= 4 && ['none', 'floydsteinberg'].includes(parts[2]) && ['fixed', 'approximate'].includes(parts[3]))
                return { brightness, contrast, floydSteinberg: parts[2] === 'floydsteinberg', approximatePalette: parts[3] === 'approximate' };
            this.report('Invalid choices. Use e.g. 20, 1.2, FloydSteinberg, approximate. Brightness: integer -255…255; contrast: finite 0…4.');
            initial = value;
        }
    }
}
