export class HexScroll {
    constructor(id) { this.element = document.getElementById(id); }
    to(top) { if (this.element) this.element.scrollTop = top; }
    dispose() { this.element = null; }
}
export function create(id) { return new HexScroll(id); }
