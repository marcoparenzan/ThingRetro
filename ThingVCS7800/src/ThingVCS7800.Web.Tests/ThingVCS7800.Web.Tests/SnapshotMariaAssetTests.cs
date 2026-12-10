using System.Diagnostics;
using System.Text.Json;
using Bunit;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class SnapshotMariaAssetTests
{
    [NodeFact]
    public async Task SyntheticSnapshotsExportExactBytesAllModesAndBoundFailures()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Thing64", "src"))) directory = directory.Parent;
        string source = Path.Combine(directory!.FullName, "ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js");
        string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            foreach (string name in new[] { "memory-view.js", "memory-maria.js", "maria-inspection.js", "snapshot-maria-assets.js" }) File.Copy(Path.Combine(source, name), Path.Combine(temp, name));
            File.Copy(Path.Combine(directory!.FullName, "ThingVCS/src/ThingVCS/ThingVCS/Maria.DisplayLists.cs"), Path.Combine(temp, "core.cs"));
            File.Copy(Path.Combine(directory.FullName, "ThingVCS7800/src/ThingVCS7800.Tests/ThingVCS7800.Tests/MariaIndirectTests.cs"), Path.Combine(temp, "core-tests.cs"));
            File.WriteAllText(Path.Combine(temp, "package.json"), "{\"type\":\"module\"}");
            File.WriteAllText(Path.Combine(temp, "test.mjs"), """
                import assert from 'node:assert/strict';
                import fs from 'node:fs';
                import {extractSnapshotAssets} from './snapshot-maria-assets.js';
                // Guard the reference formulas used by these executable fixtures against core drift.
                const core=fs.readFileSync('core.cs','utf8'), coreTests=fs.readFileSync('core-tests.cs','utf8');
                assert.ok(core.includes('byte character = Fetch(graphics + index)'));
                assert.ok(core.includes('address = (registers[20] << 8) + character + (zoneOffset << 8)'));
                assert.ok(core.includes('bool pair = indirect && (Control & 0x10) != 0'));
                assert.ok(core.includes('WriteGraphicsByte(Fetch(address + 1)'));
                for(const name of ['IndirectUsesMapByteAndCharbase','CwidthFetchesTwoBytesAndAdvancesPosition','ZoneOffsetAppliesToCharacterDataNotMap','ExtendedWidthZeroMeans32MapBytes']) assert.ok(coreTests.includes(name));
                const modes = ['160A','160B','320A','320B','320C','320D'];
                function fixture(mode) {
                    const memory = new Int16Array(65536); memory.fill(-1);
                    const r = Uint8Array.from({length:32},(_,i)=>i*7); r[12]=0x10;r[16]=0;
                    r[28]=['320B','320C'].includes(mode)?2:['320A','320D'].includes(mode)?3:0;
                    const wide=['160B','320B','320D'].includes(mode);
                    memory.set([7,0x20,0],0x1000);
                    // Explicit extended mode, width=2, palette=7, followed by terminator.
                    memory.set([0,wide?0xc0:0x40,0x30,0xfe,17,0,0],0x2000);
                    for(let y=0;y<8;y++) memory.set([y+1,201+y],0x3000+(7-y)*256);
                    return {memory,metadata:{mariaPresent:true,registers:r,bank:0}};
                }
                const output=[];
                for(const mode of modes) {
                    const f=fixture(mode), before=f.memory.slice(), regs=f.metadata.registers.slice();
                    const result=extractSnapshotAssets(f.memory,f.metadata);
                    assert.equal(result.assets.length,1,mode);assert.match(result.report,/Exported 1/);
                    const asset=JSON.parse(result.assets[0].json);
                    assert.equal(asset.Mode,mode);assert.equal(asset.ActivePalette,7);
                    assert.deepEqual([...Buffer.from(asset.Tiles[0],'base64')],[1,2,3,4,5,6,7,8]);
                    assert.deepEqual([...Buffer.from(asset.Tiles[1],'base64')],[201,202,203,204,205,206,207,208]);
                    for(let p=0;p<8;p++) assert.deepEqual([...Buffer.from(asset.Palettes[p],'base64')],[0,regs[p*4+1],regs[p*4+2],regs[p*4+3]]);
                    assert.deepEqual(f.memory,before);assert.deepEqual(f.metadata.registers,regs);output.push(result);
                    for(const cwidth of [1,2]) {
                        const f=fixture(mode);f.memory[0x2001]|=0x20;
                        f.metadata.registers[20]=0x40;f.metadata.registers[28]|=(cwidth===2?0x10:0);
                        f.memory.set([2,255],0x3000);
                        const expected=Array.from({length:2*cwidth},(_,x)=>Array.from({length:8},(_,y)=>[1,201,41,81][x]+y));
                        // Independent core formula: raw map code, CHARBASE + offset pages,
                        // then consecutive pair fetch. Code 255 exercises second-byte page carry.
                        const addresses=[];
                        for(let offset=7;offset>=0;offset--) for(let index=0;index<2;index++) {
                            const character=f.memory[0x3000+index];
                            const address=(f.metadata.registers[20]<<8)+character+(offset<<8);
                            for(let pair=0;pair<cwidth;pair++) {
                                addresses.push(address+pair);
                                f.memory[address+pair]=expected[index*cwidth+pair][7-offset];
                            }
                        }
                        const before=f.memory.slice(),regs=f.metadata.registers.slice();
                        const indirect=extractSnapshotAssets(f.memory,f.metadata);
                        assert.equal(indirect.assets.length,1,`${mode} CWIDTH${cwidth}`);
                        assert.match(indirect.report,new RegExp(`CWIDTH${cwidth}`));assert.match(indirect.report,/raster uncertainty/);
                        const a=JSON.parse(indirect.assets[0].json);
                        assert.equal(a.Mode,mode);assert.equal(a.Columns,2*cwidth);assert.equal(a.ActivePalette,7);
                        assert.ok(!a.Indirect);assert.ok(!a.Cells);
                        assert.deepEqual(a.Tiles.map(t=>[...Buffer.from(t,'base64')]),expected);
                        assert.deepEqual(a.Palettes,asset.Palettes);assert.deepEqual(a.Colors,asset.Colors);
                        assert.deepEqual(f.memory,before);assert.deepEqual(f.metadata.registers,regs);output.push(indirect);
                        // Neither missing map codes nor missing first/second graphics may be zero-filled.
                        for(const missing of [0x3000,0x3001,...addresses]) {
                            const value=f.memory[missing];f.memory[missing]=-1;
                            const result=extractSnapshotAssets(f.memory,f.metadata);
                            assert.equal(result.assets.length,0);assert.match(result.report,/unavailable/);f.memory[missing]=value;
                        }
                        // Row-offset maps remain invalid: only the original map address is read.
                        assert.equal(f.memory[0x3102],-1);
                        f.memory[0x2002]=0xff;f.memory[0x2000]=255;f.memory[0xffff]=2;
                        assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/indirect map bytes unavailable/);
                    }
                }
                let f=fixture('160A');f.memory[0x3700]=-1;
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/graphics unavailable/);
                f=fixture('160A');f.memory[0x1000]=0x27;
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/holey DMA unsupported/);
                f=fixture('160A');f.memory[0x1000]=6;
                assert.equal(extractSnapshotAssets(f.memory,f.metadata,7).assets.length,0);
                f=fixture('160A');f.memory[0x2001]=0x1e; // short, inherited mode unknown
                f.memory.set([0,0],0x2004);
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/inherited/);
                f=fixture('160A');f.memory.set([0,0xc0,0x30,0xfe,0,0,0],0x2005);
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/mixed/);
                f=fixture('160A');f.memory[0x2006]=-1;
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/incomplete/);
                f=fixture('160A');f.memory[0x2002]=0xff;
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/beyond address/);
                f=fixture('160A');f.metadata.registers[12]=255;f.metadata.registers[16]=255;
                assert.equal(extractSnapshotAssets(f.memory,f.metadata).assets.length,0);
                f=fixture('160A');f.metadata.mariaPresent=false;
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/registers unavailable/);
                f.metadata.mariaPresent=true;f.metadata.registers=[-1,...Array(31).fill(0)];
                assert.equal(extractSnapshotAssets(f.memory,f.metadata).assets.length,0);
                for(const invalid of [0,313,NaN,1.5]) assert.equal(extractSnapshotAssets(f.memory,f.metadata,invalid).assets.length,0);
                assert.equal(extractSnapshotAssets([],null).assets.length,0);
                // Repeated valid eight-row zones enforce global output cap.
                f=fixture('160A');for(let z=0;z<39;z++)f.memory.set([7,0x20,0],0x1000+z*3);
                const bounded=extractSnapshotAssets(f.memory,f.metadata,312);
                assert.equal(bounded.assets.length,16);assert.match(bounded.report,/output bound/);assert.ok(bounded.report.length<16384);
                function indirectFixture(width,cwidth) {
                    const f=fixture('160A');f.memory[0x2001]=0x60;f.memory[0x2003]=0xe0|((32-width)&31);
                    f.metadata.registers[20]=0x40;f.metadata.registers[28]|=cwidth===2?16:0;
                    for(let i=0;i<width;i++) f.memory[0x3000+i]=2;
                    for(let offset=0;offset<8;offset++) f.memory.set([0x55,0xaa],0x4002+offset*256);
                    return f;
                }
                // Raw code 2 is not multiplied by CWIDTH: matches core's $1b02/$1b03 test.
                for(const [width,cwidth] of [[32,1],[16,2]]) {
                    f=indirectFixture(width,cwidth);
                    const result=extractSnapshotAssets(f.memory,f.metadata),a=JSON.parse(result.assets[0].json);
                    assert.equal(a.Columns,32);assert.equal(a.Tiles.length,32);
                    for(let x=0;x<32;x++) assert.deepEqual([...Buffer.from(a.Tiles[x],'base64')],Array(8).fill(cwidth===2&&x%2?0xaa:0x55));
                    output.push(result);
                }
                for(const width of [17,32]) {
                    f=indirectFixture(width,2);const result=extractSnapshotAssets(f.memory,f.metadata);
                    assert.equal(result.assets.length,0);assert.match(result.report,/unsupported expanded length/);
                }
                f=indirectFixture(1,2);f.metadata.registers[20]=0xf9;f.memory[0x3000]=255;
                f.memory[0xffff]=0x55; // second fetch is $10000, core wraps, exporter must not.
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/beyond address space/);
                f=indirectFixture(1,1);f.metadata.registers[20]=0xfa;
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/beyond address space/);
                f=indirectFixture(1,2);f.memory[0x1000]=0x47;
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/holey DMA unsupported/);
                f=indirectFixture(1,2);f.memory[0x1000]=6;
                assert.match(extractSnapshotAssets(f.memory,f.metadata,7).report,/eight-row/);
                f=indirectFixture(1,2);
                assert.match(extractSnapshotAssets(f.memory,f.metadata,4).report,/eight-row/);
                f=indirectFixture(1,2);f.metadata.registers[28]|=1;
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/read mode unavailable.*raster uncertainty/);
                f=indirectFixture(1,2);f.memory.set([0,0xc0,0x30,0xfe,0,0,0],0x2005);
                assert.match(extractSnapshotAssets(f.memory,f.metadata).report,/mixed/);
                // Full expanded assets use the same global limits, with the expanded byte count.
                f=indirectFixture(16,2);for(let z=0;z<39;z++)f.memory.set([7,0x20,0],0x1000+z*3);
                const expandedBound=extractSnapshotAssets(f.memory,f.metadata,312);
                assert.equal(expandedBound.assets.length,16);assert.match(expandedBound.report,/4096 graphics bytes/);
                assert.ok(expandedBound.assets.every(a=>a.json.length<=8192));assert.ok(expandedBound.report.length<16384);
                fs.writeFileSync('output.json',JSON.stringify(output));
                """);
            using var process = Process.Start(new ProcessStartInfo(NodeFactAttribute.Node!) { WorkingDirectory = temp, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "test.mjs" } })!;
            Task<string> output = process.StandardOutput.ReadToEndAsync(), error = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(timeout.Token);
            Assert.True(process.ExitCode == 0, await output + "\n" + await error);
            var extractions = JsonSerializer.Deserialize<List<SnapshotMariaExtraction>>(File.ReadAllText(Path.Combine(temp, "output.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            foreach (var extraction in extractions)
            {
                var asset = MariaTileSet.Parse(Assert.Single(extraction.Assets).Json);
                Assert.Equal(7, asset.ActivePalette);
                Assert.Equal(asset.Columns == 32 ? Enumerable.Repeat((byte)0x55, 8).ToArray() : new byte[] { 1,2,3,4,5,6,7,8 }, asset.Tiles[0]);
                Assert.False(asset.Indirect);
                Assert.Null(asset.Cells);
                var saved = SnapshotMariaAssetWriter.Save(new Project("test", temp), extraction);
                var persisted = MariaTileSet.Parse(File.ReadAllText(Path.Combine(temp, saved.Assets[0])));
                Assert.Equal(asset.Mode, persisted.Mode);
                Assert.Equal(asset.Columns, persisted.Columns);
                Assert.Equal(asset.ActivePalette, persisted.ActivePalette);
                Assert.Equal(asset.Colors, persisted.Colors);
                for (int i = 0; i < asset.Tiles.Count; i++) Assert.Equal(asset.Tiles[i], persisted.Tiles[i]);
                for (int p = 0; p < 8; p++) Assert.Equal(asset.Palettes![p], persisted.Palettes![p]);
            }
        }
        finally { Directory.Delete(temp, true); }
    }

    [Fact]
    public void WriterValidatesBeforeIoAndDoesNotOverwrite()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var project = new Project("test", folder);
        var asset = new MariaTileSet(); asset.EnablePalettes();
        var payload = new SnapshotMariaExtraction { Assets = [new() { Json = asset.Json() }], Report = "Best effort snapshot" };
        try
        {
            var invalid = new SnapshotMariaExtraction { Assets = [payload.Assets[0], new() { Json = "{}" }] };
            Assert.Throws<InvalidDataException>(() => SnapshotMariaAssetWriter.Save(project, invalid));
            Assert.False(Directory.Exists(folder));
            var a = SnapshotMariaAssetWriter.Save(project, payload);
            byte[] before = project.ReadBytes(a.Assets[0]);
            var b = SnapshotMariaAssetWriter.Save(project, payload);
            Assert.NotEqual(a.Assets[0], b.Assets[0]);
            Assert.Equal(before, project.ReadBytes(a.Assets[0]));
            Assert.Contains(a.Assets[0], project.ReadText(a.ReportPath));
            Assert.Throws<InvalidDataException>(() => SnapshotMariaAssetWriter.Save(project, new() { Report = new string('x',16385) }));
            var empty = SnapshotMariaAssetWriter.Save(project, new() { Report = "Skipped unavailable" });
            Assert.Empty(empty.Assets); Assert.Contains("Skipped unavailable", project.ReadText(empty.ReportPath));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public async Task ExplicitMemoryActionAndReportAreSeparateFromPngConversion()
    {
        using var context = new BunitContext(); context.JSInterop.Mode = JSRuntimeMode.Loose;
        int budget = 0;
        var memory = context.Render<MemoryViewer>(p => p.Add(x => x.Visible,true).Add(x => x.OnExportMaria, value => budget=value));
        Assert.True(memory.FindAll("button").Single(b => b.TextContent == "Export snapshot MARIA").HasAttribute("disabled"));
        await memory.InvokeAsync(() => memory.Instance.SnapshotTaken());
        memory.Find("input[aria-label='Export DLL scanline budget']").Change("16");
        memory.FindAll("button").Single(b => b.TextContent == "Export snapshot MARIA").Click(); Assert.Equal(16,budget);
        string? opened=null;
        var panel=context.Render<CapturePanel>(p => p.Add(x=>x.Visible,true).Add(x=>x.SnapshotFiles,new[]{"captures/test.maria.json","captures/test.report.txt"}).Add(x=>x.SnapshotReport,"Skipped indirect; best effort").Add(x=>x.OnOpen,path=>opened=path));
        panel.FindAll("button").Single(b=>b.TextContent=="test.report.txt").Click();
        Assert.Equal("captures/test.report.txt",opened);Assert.Contains("Skipped indirect",panel.Find("pre").TextContent);
        Assert.Empty(panel.FindAll("img"));
    }
}
