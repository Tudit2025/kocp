# Operations tooling

See [operations runtime](../../Docs/guides/operations-runtime.md) for scope, the out-of-match workshop and explicit unfinished integration work.

`export_catalog.py` generates immutable C# planning data from the current workbooks; `--check` verifies it is current. `check.ps1` compiles and checks the engine-free rules in `Temp/OperationsChecks` using .NET 8. It does not run a Unity scene or certify production integration.
