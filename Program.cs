using System.CommandLine;
using System.Text;
using System.Text.Json;
using Azure.Identity;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;

// Defaults match the INT environment from:
//   .ev2/ServiceGroupRoot/Parameters/GlobalInt/EASTUS/EventHubReaders/
//       WebJobEcadlEventConsumer.Parameters.json
const string DefaultNamespace = "postbilleventsint-one.servicebus.windows.net";
const string DefaultEventHub = "sapinvoiceevents";

// Existing blob used by default:
// https://datavlinvoiceint.blob.core.windows.net/ecadl-blob-event/
//   invoice/2026/05/15/9884672488_20260515T063922Z_test1234.json
const string DefaultFileName = "invoice/2026/05/15/9884672488_20260515T063922Z_test1234.json";
const string DefaultInvoiceNumber = "9884672488";

var namespaceOption = new Option<string>(
    name: "--namespace",
    description: "Fully-qualified Event Hubs namespace (e.g. <ns>.servicebus.windows.net).",
    getDefaultValue: () => DefaultNamespace);

var eventHubOption = new Option<string>(
    name: "--event-hub",
    description: "Event hub name.",
    getDefaultValue: () => DefaultEventHub);

var fileNameOption = new Option<string>(
    name: "--file-name",
    description: "Blob fileName (relative path inside the container) to put on the event payload.",
    getDefaultValue: () => DefaultFileName);

var invoiceNumberOption = new Option<string>(
    name: "--invoice-number",
    description: "InvoiceNumber to put on the event payload.",
    getDefaultValue: () => DefaultInvoiceNumber);

var countOption = new Option<int>(
    name: "--count",
    description: "Number of identical events to send (useful for retry/dup testing).",
    getDefaultValue: () => 1);

var partitionKeyOption = new Option<string?>(
    name: "--partition-key",
    description: "Optional partition key for the event batch.",
    getDefaultValue: () => null);

var dryRunOption = new Option<bool>(
    name: "--dry-run",
    description: "Print the payload without publishing.",
    getDefaultValue: () => false);

var root = new RootCommand("Publishes ECADL split-billing invoice events to Event Hub for local testing.")
{
    namespaceOption,
    eventHubOption,
    fileNameOption,
    invoiceNumberOption,
    countOption,
    partitionKeyOption,
    dryRunOption,
};

root.SetHandler(async (context) =>
{
    var ns = context.ParseResult.GetValueForOption(namespaceOption)!;
    var hub = context.ParseResult.GetValueForOption(eventHubOption)!;
    var fileName = context.ParseResult.GetValueForOption(fileNameOption)!;
    var invoiceNumber = context.ParseResult.GetValueForOption(invoiceNumberOption)!;
    var count = context.ParseResult.GetValueForOption(countOption);
    var partitionKey = context.ParseResult.GetValueForOption(partitionKeyOption);
    var dryRun = context.ParseResult.GetValueForOption(dryRunOption);

    // Payload contract (Split Billing V1.MD §3.3):
    //   { "fileName": "...", "invoiceNumber": "..." }
    var payload = new
    {
        fileName,
        invoiceNumber,
    };

    var json = JsonSerializer.Serialize(
        payload,
        new JsonSerializerOptions { WriteIndented = true });

    Console.WriteLine("=== Event payload ===");
    Console.WriteLine(json);
    Console.WriteLine();
    Console.WriteLine($"Namespace : {ns}");
    Console.WriteLine($"EventHub  : {hub}");
    Console.WriteLine($"Count     : {count}");
    if (partitionKey is not null)
    {
        Console.WriteLine($"PartKey   : {partitionKey}");
    }

    if (dryRun)
    {
        Console.WriteLine();
        Console.WriteLine("--dry-run set; nothing published.");
        return;
    }

    // Managed Identity only (no shared keys / SAS) per design contract §3.7.
    // Locally this falls back to az-cli / VS / VS Code creds via DefaultAzureCredential.
    var credential = new DefaultAzureCredential(includeInteractiveCredentials: true);

    await using var producer = new EventHubProducerClient(ns, hub, credential);

    var batchOptions = new CreateBatchOptions();
    if (!string.IsNullOrEmpty(partitionKey))
    {
        batchOptions.PartitionKey = partitionKey;
    }

    using var batch = await producer.CreateBatchAsync(batchOptions);

    var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
    for (var i = 0; i < count; i++)
    {
        var eventData = new EventData(bytes)
        {
            ContentType = "application/json",
        };

        if (!batch.TryAdd(eventData))
        {
            throw new InvalidOperationException(
                $"Event {i} too large to fit in the batch.");
        }
    }

    await producer.SendAsync(batch);

    Console.WriteLine();
    Console.WriteLine($"Sent {count} event(s) to {hub} on {ns}.");
});

return await root.InvokeAsync(args);
