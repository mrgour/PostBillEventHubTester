# EcadlEventTester

Small local CLI to publish an **ECADL → PostBill split-billing invoice** notification
to Event Hub for testing the `EcadlEventConsumer` WebJob.

It mirrors the payload contract defined in
`Split Billing V1.MD §3.3`:

```json
{
  "fileName": "invoice/{YYYY}/{MM}/{DD}/{InvoiceNumber}_{yyyyMMddTHHmmssZ}_{PipelineRunId}.json",
  "invoiceNumber": "INV-123456"
}
```

The defaults target the **INT** environment from
`.ev2/ServiceGroupRoot/Parameters/GlobalInt/EASTUS/EventHubReaders/WebJobEcadlEventConsumer.Parameters.json`:

| Setting   | Value |
|-----------|-------|
| Namespace | `postbilleventsint-one.servicebus.windows.net` |
| Event Hub | `sapinvoiceevents` |
| Default blob | `https://datavlinvoiceint.blob.core.windows.net/ecadl-blob-event/invoice/2026/05/15/9884672488_20260515T063922Z_test1234.json` |

## Prereqs

1. .NET 8 SDK.
2. Logged in with an identity that has **`Azure Event Hubs Data Sender`** on
   `sapinvoiceevents` (per design §3.7 — Managed Identity only, no SAS / keys):

   ```powershell
   az login
   az account set --subscription <sub-with-postbilleventsint-one>
   ```

   `DefaultAzureCredential` will pick up the `az` session (or VS / VS Code creds).

## Run

From this folder:

```powershell
# Dry run — just print the payload, don't publish
dotnet run -- --dry-run

# Publish a single event against the pre-existing test blob (INT defaults)
dotnet run

# Override fileName / invoiceNumber for a different blob
dotnet run -- `
  --file-name "invoice/2026/05/15/9884672488_20260515T063922Z_test1234.json" `
  --invoice-number "9884672488"

# Send N copies (handy for duplicate / retry testing)
dotnet run -- --count 5

# Point at a different namespace / hub
dotnet run -- `
  --namespace "<ns>.servicebus.windows.net" `
  --event-hub "sapinvoiceevents" `
  --partition-key "9884672488"
```

## All options

| Option | Default |
|--------|---------|
| `--namespace` | `postbilleventsint-one.servicebus.windows.net` |
| `--event-hub` | `sapinvoiceevents` |
| `--file-name` | `invoice/2026/05/15/9884672488_20260515T063922Z_test1234.json` |
| `--invoice-number` | `9884672488` |
| `--count` | `1` |
| `--partition-key` | _(none)_ |
| `--dry-run` | `false` |
