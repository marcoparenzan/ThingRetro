import { registerAsm6502 } from './asm6502.js';
import { snapshots } from './memory-view.js';
import { ConversionOptionsDialog } from './conversion-options.js';
export class StudioEditor {
    constructor(element, dotnet) {
        this.dotnet=dotnet; this.models=new Map(); this.pending=null;
        this.editor=monaco.editor.create(element,{ model:null,theme:'thingvcs7800',fontFamily:'Cascadia Mono, Consolas, monospace',fontSize:14,tabSize:4,insertSpaces:true,automaticLayout:true,minimap:{enabled:true},renderWhitespace:'selection',mouseWheelZoom:true,scrollbar:{verticalScrollbarSize:10,horizontalScrollbarSize:10,useShadows:false}});
        this.keys=e=>{const command=e.key==='F5'?'run':e.key==='F7'?'build':(e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='s'?'save':null;if(command){e.preventDefault();dotnet.invokeMethodAsync('Command',command).catch(()=>{});}};
        this.ready = new Set();
        this.requests = new Map();
        this.messages = event => this.receive(event);
        window.addEventListener('keydown',this.keys,true);window.addEventListener('message',this.messages);
    }
    open(path,text,language='plaintext'){
        if(!this.models.has(path)){
            const model=monaco.editor.createModel(text,language,monaco.Uri.parse('file:///'+encodeURI(path)));
            const entry={path,model,saved:model.getAlternativeVersionId(),dirty:false};
            this.models.set(path,entry);
            model.onDidChangeContent(()=>{
                if(entry.reloading)return;
                const dirty=model.getAlternativeVersionId()!==entry.saved;
                if(dirty!==entry.dirty){entry.dirty=dirty;this.dotnet.invokeMethodAsync('Changed',entry.path,dirty).catch(()=>{});}
            });
        }
        monaco.editor.setModelLanguage(this.models.get(path).model,language);
        this.show(path);
    }
    show(path){const entry=this.models.get(path);if(!entry)return;this.editor.setModel(entry.model);this.editor.focus();this.editor.layout();}
    text(path){return this.models.get(path)?.model.getValue()??'';}
    saved(path){const entry=this.models.get(path);if(entry){entry.saved=entry.model.getAlternativeVersionId();entry.dirty=false;}}
    reload(path,text){const entry=this.models.get(path);if(!entry||entry.model.getValue()===text)return;entry.reloading=true;entry.model.pushEditOperations([],[{range:entry.model.getFullModelRange(),text}],()=>null);entry.reloading=false;this.saved(path);}
    close(path){const entry=this.models.get(path);if(!entry)return;if(this.editor.getModel()===entry.model)this.editor.setModel(null);entry.model.dispose();this.models.delete(path);}
    confirmClose(path){return !this.models.get(path)?.dirty||this.confirmDiscard(path);}
    rename(path,next){const entry=this.models.get(path);if(!entry)return;this.models.delete(path);entry.path=next;this.models.set(next,entry);}
    confirmDelete(path){return confirm('Delete '+path+' and all files inside it? This cannot be undone.');}
    confirmDiscard(path){return confirm('Discard unsaved changes to '+path+'?');}
    chooseConversionMode(initial='160A'){const value=prompt('MARIA conversion mode: 160A, 160B, 320A, 320B, 320C, or 320D', initial);return value===null?null:value.trim().toUpperCase();}
    chooseConversionOptions(){return new ConversionOptionsDialog().choose();}
    confirmConversion(mode='160A',fit=''){return confirm(fit+'Convert PNG to MARIA '+mode+'? This is a lossy conversion. '+(fit?'Resampling (when needed) precedes conversion. The following color description applies to the fixed palette; approximate selection replaces foreground slots. ':'')+(mode==='320A'?'Target pixels are quantized to two colors ($00/$86).':mode==='160A'?'Adjacent pixel pairs will be merged and quantized to four initial colors ($00/$36/$86/$CE).':'Bytes are selected against the fixed palette, including this mode’s shared-color and transparent-cell constraints. Width must be divisible by 4 (160B/320B/320D) or 8 (320C).')+' The preview palette is approximate. A new tile asset will be created; the PNG is unchanged.');}
    goto(path,line){this.show(path);const model=this.models.get(path)?.model;if(!model)return;line=Math.max(1,Math.min(line,model.getLineCount()));this.editor.revealLineInCenter(line);this.editor.setPosition({lineNumber:line,column:1});this.editor.focus();}
    markers(path,markers){const model=this.models.get(path)?.model;if(!model)return;monaco.editor.setModelMarkers(model,'thingvcs7800',markers.map(m=>({severity:monaco.MarkerSeverity.Error,message:m.message,startLineNumber:m.line,startColumn:model.getLineFirstNonWhitespaceColumn(m.line)||1,endLineNumber:m.line,endColumn:model.getLineMaxColumn(m.line)})));}
    computerTarget() { return this.own && !this.own.closed ? this.own : document.getElementById('computer')?.contentWindow ?? null; }
    receive(event) {
        if (event.origin !== location.origin || event.source !== this.computerTarget()) return;
        if (event.data?.type === 'ready') {
            this.ready.add(event.source);
            if (this.pending && (!this.pending.target || this.pending.target === event.source)) {
                event.source.postMessage(this.pending.message, location.origin);
                this.pending = null;
            }
        } else if (event.data?.type === 'status') {
            this.dotnet.invokeMethodAsync('ComputerStatus', event.data.text).catch(() => {});
        } else {
            const request = this.requests.get(event.data?.type);
            if (request && request.target === event.source) {
                clearTimeout(request.timer);
                this.requests.delete(event.data.type);
                request.resolve(event.data);
            }
        }
    }
    run(name, bytes) {
        const target = this.computerTarget();
        const message = { type: 'load', name, bytes: bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes) };
        if (target && this.ready.has(target)) {
            target.postMessage(message, location.origin);
            target.postMessage({ type: 'focus' }, location.origin);
            this.pending = null;
        } else this.pending = { target, message };
    }
    ownWindow(url) {
        this.own = window.open(url, 'thingvcs7800-computer');
        if (!this.own) throw new Error('The browser blocked the Computer window');
        clearInterval(this.windowWatch);
        this.windowWatch = setInterval(() => {
            if (this.own?.closed) {
                this.ready.delete(this.own);
                this.own = null;
                clearInterval(this.windowWatch);
                this.dotnet.invokeMethodAsync('ComputerWindowClosed').catch(() => {});
            }
        }, 250);
    }
    focusWindow() {
        const target = this.computerTarget();
        target?.focus();
        target?.postMessage({ type: 'focus' }, location.origin);
    }
    async snapshotRam() {
        const response = await this.requestMonitor('memory');
        return snapshots.setPayload(response.bytes);
    }
    async captureScreen() {
        const response = await this.requestMonitor('capture');
        if (typeof response.png !== 'string') throw new Error('Invalid Computer capture response');
        return response.png;
    }
    requestMonitor(type) {
        const target = this.computerTarget();
        if (!target) return Promise.reject(new Error('Computer is not running'));
        if (this.requests.has(type)) return Promise.reject(new Error('A ' + type + ' request is already pending'));
        return new Promise((resolve, reject) => {
            const message = type === 'capture'
                ? 'The Atari 7800 does not answer the capture: it was published before captures existed.'
                : 'The Atari 7800 does not answer: it was published before the memory viewer existed.';
            const timer = setTimeout(() => {
                this.requests.delete(type);
                reject(new Error(message + ' Publish it again: dotnet publish ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer -c Release -o D:\\Dev\\BuildArtifacts\\ThingVCS7800\\web'));
            }, 5000);
            this.requests.set(type, { target, resolve, reject, timer });
            target.postMessage({ type }, location.origin);
        });
    }
    stopComputer() {
        this.pending = null;
        this.ready.clear();
        this.own?.close();
        this.own = null;
        clearInterval(this.windowWatch);
        for (const request of this.requests.values()) {
            clearTimeout(request.timer);
            request.reject(new Error('Computer was turned off'));
        }
        this.requests.clear();
    }
    dispose() {
        this.stopComputer();
        snapshots.clear();
        window.removeEventListener('keydown', this.keys, true);
        window.removeEventListener('message', this.messages);
        this.editor.dispose();
        for (const entry of this.models.values()) entry.model.dispose();
    }
}
export async function create(elementId,dotnet,language){
    const base='https://cdn.jsdelivr.net/npm/monaco-editor@0.52.2/min/';
    if(!globalThis.monaco){require.config({paths:{vs:base+'vs'}});await new Promise((resolve,reject)=>require(['vs/editor/editor.main'],resolve,reject));}
    registerAsm6502(language.mnemonics,language.directives,language.descriptions,language.hardware ?? []);
    return new StudioEditor(document.getElementById(elementId),dotnet);
}
