using System.Diagnostics;

namespace ThingVCS7800.Web.Tests;

public sealed class ConversionOptionsJavaScriptTests
{
    [NodeFact]
    public async Task DialogDefaultsBoundsExplicitChoicesRetryAndCancelContract()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Thing64", "src"))) directory = directory.Parent;
        string root = directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found");
        string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
        try
        {
            File.Copy(Path.Combine(root, "ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js/conversion-options.js"), Path.Combine(temp, "conversion-options.mjs"));
            File.WriteAllText(Path.Combine(temp, "test.mjs"), """
                import assert from 'node:assert/strict';
                import {ConversionOptionsDialog} from './conversion-options.mjs';
                const defaults={brightness:0,contrast:1,floydSteinberg:false,approximatePalette:false};
                const dialog=new ConversionOptionsDialog((message,initial)=>{assert.match(message,/Cancel writes nothing/);assert.match(message,/none \/ FloydSteinberg/);assert.match(message,/fixed \/ approximate/);return initial;});
                assert.deepEqual(dialog.choose(),defaults);
                assert.equal(new ConversionOptionsDialog(()=>null).choose(),null);
                assert.deepEqual(new ConversionOptionsDialog(()=> ' -255, 0, FloydSteinberg, APPROXIMATE ').choose(),{brightness:-255,contrast:0,floydSteinberg:true,approximatePalette:true});
                assert.deepEqual(new ConversionOptionsDialog(()=> '255,4,none,fixed').choose(),{...defaults,brightness:255,contrast:4});
                for(const invalid of ['256,1,none,fixed','-256,1,none,fixed','0,4.1,none,fixed','0,-1,none,fixed','0,NaN,none,fixed','0,Infinity,none,fixed','1.5,1,none,fixed','0,1,yes,fixed','0,1,none,auto',',1,none,fixed','0,,none,fixed','0,1']){
                    let asks=0,reports=0;
                    assert.equal(new ConversionOptionsDialog((message,initial)=>{asks++;if(asks===1)return invalid;assert.equal(initial,invalid);return null;},()=>reports++).choose(),null);
                    assert.equal(asks,2);assert.equal(reports,1);
                }
                let tries=0;
                assert.deepEqual(new ConversionOptionsDialog(()=>++tries===1?'bad':'0,1,none,fixed',()=>{}).choose(),defaults);
                console.log('Conversion dialog choices/defaults/bounds/retry/cancellation passed');
                """);
            using var process = Process.Start(new ProcessStartInfo(NodeFactAttribute.Node!)
            { WorkingDirectory = temp, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "test.mjs" } })!;
            Task<string> output = process.StandardOutput.ReadToEndAsync(), error = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30)); await process.WaitForExitAsync(timeout.Token);
            Assert.True(process.ExitCode == 0, await output + "\n" + await error);
        }
        finally { Directory.Delete(temp, true); }
    }
}
