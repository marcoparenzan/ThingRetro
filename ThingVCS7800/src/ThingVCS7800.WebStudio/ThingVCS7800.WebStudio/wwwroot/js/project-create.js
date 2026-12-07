export class ProjectCreate {
    choose() {
        const value = prompt('Project template: Empty, Display, or SuperGame', 'Empty');
        return value === null ? null : value.trim();
    }
    dispose() {}
}
export function create() { return new ProjectCreate(); }
