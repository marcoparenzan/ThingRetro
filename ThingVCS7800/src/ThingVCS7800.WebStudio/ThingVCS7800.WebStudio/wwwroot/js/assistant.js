export class AssistantChat {
    constructor(dotnet) {
        this.dotnet=dotnet; this.panel=document.getElementById('assistant-panel'); this.input=document.getElementById('assistant-input');
        this.key=e=>{if(e.key==='Enter'&&!e.shiftKey&&!e.isComposing){e.preventDefault();document.getElementById('assistant-send')?.click();}};
        this.drag=e=>{if(e.dataTransfer?.types.includes('Files'))e.preventDefault();};
        this.drop=e=>{e.preventDefault();this.attach(e.dataTransfer?.files);};
        this.paste=e=>{const files=[...(e.clipboardData?.items??[])].filter(i=>i.kind==='file').map(i=>i.getAsFile()).filter(Boolean);if(files.length){e.preventDefault();this.attach(files);}};
        this.input?.addEventListener('keydown',this.key);this.input?.addEventListener('paste',this.paste);
        this.panel?.addEventListener('dragover',this.drag);this.panel?.addEventListener('drop',this.drop);
    }
    async attach(files){
        for(const file of [...(files??[])].slice(0,20)){
            if(!this.dotnet)return;
            if(file.size>512*1024){await this.dotnet.invokeMethodAsync('AttachmentError',file.name+': exceeds 512 KiB').catch(()=>{});continue;}
            const bytes=new Uint8Array(await file.arrayBuffer());
            if(this.dotnet)await this.dotnet.invokeMethodAsync('AttachDropped',file.name,bytes).catch(()=>{});
        }
    }
    scroll(){const messages=document.getElementById('assistant-messages');if(messages)messages.scrollTop=messages.scrollHeight;}
    dispose(){this.input?.removeEventListener('keydown',this.key);this.input?.removeEventListener('paste',this.paste);this.panel?.removeEventListener('dragover',this.drag);this.panel?.removeEventListener('drop',this.drop);this.dotnet=null;this.input=null;this.panel=null;}
}
export function create(dotnet){return new AssistantChat(dotnet);}
