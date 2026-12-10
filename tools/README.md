# Repository scripts

| Script | What it does |
| --- | --- |
| `Install-Roms.ps1` | Copies the system ROMs into every machine (calls the machine's own script) |
| `Run-Tests.ps1` | Runs the test suites, one line each |
| `Publish-Web.ps1` | Publishes the web computers of Thing64 and Thing65 |
| `Start-Studios.ps1`, `Stop-Studios.ps1` | Starts and stops their studios |
| `Install-Tool.ps1` | Packs and installs the `thing64` / `thing65` command lines |

Scripts that belong to one machine are in its own `tools` folder (`Thing64`, `Thing65`, `ThingCommodore`,
`ThingVCS7800`).
