using System.Diagnostics;
using System.Text.Json;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaMemoryJavaScriptTests
{
    [NodeFact]
    public async Task BrowserDecoderMatchesCoreAndDllInspectionIsBounded()
    {
        var directory=new DirectoryInfo(AppContext.BaseDirectory);
        while(directory is not null&&!Directory.Exists(Path.Combine(directory.FullName,"Thing64","src")))directory=directory.Parent;
        string root=directory?.FullName??throw new DirectoryNotFoundException("Repository root not found");
        string source=Path.Combine(root,"ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js");
        string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
        try
        {
            File.Copy(Path.Combine(source,"memory-view.js"),Path.Combine(temp,"memory-view.mjs"));
            File.WriteAllText(Path.Combine(temp,"memory-maria.mjs"),File.ReadAllText(Path.Combine(source,"memory-maria.js")).Replace("'./memory-view.js'","'./memory-view.mjs'"));
            var expected=MariaModeCodec.Modes.Select(mode=>new{mode,width=MariaModeCodec.Width(mode),values=new[]{0,7}.SelectMany(p=>Enumerable.Range(0,256).SelectMany(b=>Enumerable.Range(0,MariaModeCodec.Width(mode)).Select(x=>MariaModeCodec.RegisterIndex((byte)b,x,p,mode)))).ToArray()}).ToArray();
            File.WriteAllText(Path.Combine(temp,"expected.json"),JsonSerializer.Serialize(expected));
            File.WriteAllText(Path.Combine(temp,"test.mjs"),"""
                import assert from 'node:assert/strict';
                import fs from 'node:fs';
                import {registerIndex,inspectDll} from './memory-maria.mjs';
                import {SnapshotStore} from './memory-view.mjs';
                const expected=JSON.parse(fs.readFileSync(new URL('./expected.json',import.meta.url),'utf8'));
                for(const block of expected){let i=0;for(const p of [0,7])for(let b=0;b<256;b++)for(let x=0;x<block.width;x++)assert.equal(registerIndex(b,x,p,block.mode),block.values[i++],`${block.mode} ${b}/${x}/${p}`);}
                assert.throws(()=>registerIndex(0,0,0,'unknown'));
                assert.throws(()=>registerIndex(0,NaN,0,'160A'));
                const memory=new Int16Array(65536);memory.fill(-1);const regs=new Uint8Array(32);regs[28]=0x50;
                memory.set([7,0xc4,0],0xc100);memory.set([0,0x60,0xc5,0xff,0,0,0],0xc400);
                const report=inspectDll(memory,regs,0xc100,8);
                assert.equal(report.incomplete,false);assert.equal(report.zones.length,1);
                assert.equal(report.zones[0].offset,7);assert.equal(report.zones[0].objects[0].indirect,true);
                assert.equal(report.zones[0].objects[0].mode,'160A');assert.equal(report.zones[0].objects[0].palette,7);
                memory[0xc402]=-1;assert.equal(inspectDll(memory,regs,0xc100,8).incomplete,true);
                memory.set([0,0x1f,0xc5,0,0,0],0xc400);assert.equal(inspectDll(memory,regs,0xc100,8).zones[0].objects[0].mode,null);
                memory.fill(0);memory.set([7,0xc4,0],0xc100);for(let i=0;i<64;i++)memory[0xc401+i*4]=0x1f;
                assert.match(inspectDll(memory,regs,0xc100,8).reason,/bound/);
                const store=new SnapshotStore(),payload=new Uint8Array(131245);payload[0]=1;payload[131233]=2;payload[131073]=0x86;
                payload[131241]=255;payload[131242]=255;payload[131243]=255;payload[131244]=255;
                store.setPayload(payload);assert.equal(store.metadata.mariaPresent,true);assert.equal(store.metadata.registers[0],0x86);
                const prior=store.current,meta=store.metadata;payload[131233]=8;assert.throws(()=>store.setPayload(payload));assert.equal(store.current,prior);assert.equal(store.metadata,meta);
                store.clear();assert.equal(store.current,null);assert.equal(store.metadata,null);
                console.log('Decoder, DLL bounds, unknown write mode and atomic metadata tests passed');
                """);
            using var process=Process.Start(new ProcessStartInfo(NodeFactAttribute.Node!){WorkingDirectory=temp,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,ArgumentList={"test.mjs"}})!;
            Task<string> output=process.StandardOutput.ReadToEndAsync(),error=process.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));await process.WaitForExitAsync(timeout.Token);
            Assert.True(process.ExitCode==0,await output+"\n"+await error);
        }
        finally{Directory.Delete(temp,true);}
    }
}

public sealed class NodeFactAttribute : FactAttribute
{
    public static string? Node {get;}=FindNode();
    public NodeFactAttribute(){if(Node is null)Skip="Node runtime not installed; browser JavaScript parity test requires Node (no download attempted)";}
    static string? FindNode()
    {
        string? configured=Environment.GetEnvironmentVariable("NODE_EXE");if(configured is not null&&File.Exists(configured))return configured;
        foreach(string folder in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator))
        {string file=Path.Combine(folder,OperatingSystem.IsWindows()?"node.exe":"node");if(File.Exists(file))return file;}
        string packs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet","packs");
        if(!Directory.Exists(packs))return null;
        foreach(string pack in Directory.EnumerateDirectories(packs,"Microsoft.NET.Runtime.Emscripten.*.Node.*").OrderDescending())
        foreach(string version in Directory.EnumerateDirectories(pack).OrderDescending())
        {string file=Path.Combine(version,"tools","bin","node.exe");if(File.Exists(file))return file;}
        return null;
    }
}
