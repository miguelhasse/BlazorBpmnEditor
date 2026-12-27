# Simulation console sample

Runs a versioned simulation scenario against a BPMN file headlessly with `Hasseware.Bpmn.Simulation`,
prints the compilation diagnostics and the structured journal, and verifies that the recorded
timeline replays to the same state without any host service.

```pwsh
dotnet run --project samples\SimulationConsole
dotnet run --project samples\SimulationConsole -- path\to\process.bpmn path\to\scenario.json
```

The defaults are the playground's `order-process.bpmn` and [`order-scenario.json`](order-scenario.json),
which validates an order, chooses the "Yes" branch of the gateway, mocks a two-hour shipping task,
and advances virtual time until it completes. The exit code is `0` when the scenario ends in its
expected status.
