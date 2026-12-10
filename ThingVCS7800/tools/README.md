# Atari 7800 scripts

| Script | What it does |
| --- | --- |
| `Start-Studio.ps1` | Builds, tests, publishes the web computer and starts the Studio (port 5078) |
| `Smoke-Studio.ps1` | HTTP and browser acceptance checks of the published Studio |
| `Verify-Studio.proj` | MSBuild targets that run the two scripts above |
| `Stage-Samples.ps1` | Copies the teaching samples into editable project folders |
| `Download-Reference.ps1` | Fetches the third-party reference sources into `../docs/reference` |
