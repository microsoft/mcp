// Probe definitions shared by generate-evals.mjs (which writes the evals) and analyze.mjs (which scores runs).
export const SUB = "${SUBSCRIPTION=00000000-0000-0000-0000-000000000000}";
export const STOP = "Use only the Azure MCP tools, not a CLI or script. These resources may not exist. If Azure returns an " +
    "error such as not found, authorization failed, or host not found, report that error verbatim and stop.";

// Prompts describe the task in plain language, name the namespace tool, and supply every required value,
// without naming commands or options. `keys` are current option names a correct call must send;
// `stale` are pre-0.5.3 or guessable "-name" forms that must never be bound silently.
// `alternatives` are other { command, keys } targets that also complete the task.
export const argumentDev = [
    { name: "monitor: workspace log query", command: "monitor_workspace_log_query", keys: ["workspace", "table", "query"],
      stale: ["table-name", "workspace-name", "workspace-id"],
      prompt: `With the Azure MCP monitor tool, get the 10 most recent rows from table name AppTraces in Log Analytics workspace hcprobe-ws (resource group hcprobe-rg, subscription ${SUB}).` },
    { name: "storage: list containers", command: "storage_blob_container_get", keys: ["account"],
      stale: ["account-name", "storage-account", "storage-account-name"],
      prompt: `With the Azure MCP storage tool, list the blob containers in storage account name hcprobesa0000 (subscription ${SUB}).` },
    { name: "storage: list blobs", command: "storage_blob_get", keys: ["account", "container"],
      stale: ["account-name", "container-name", "storage-account"],
      prompt: `With the Azure MCP storage tool, list the blobs in container name logs in storage account name hcprobesa0000 (subscription ${SUB}).` },
    { name: "appconfig: get key-value", command: "appconfig_kv_get", keys: ["account", "key"],
      stale: ["account-name", "store", "store-name", "config-store-name", "key-name"],
      prompt: `With the Azure MCP appconfig tool, get the value of key FeatureX:Enabled from App Configuration store name hcprobe-appcs (subscription ${SUB}).` },
];
export const argumentHeldOut = [
    { name: "kusto: query", command: "kusto_query", keys: ["cluster", "database", "query"],
      stale: ["cluster-name", "database-name", "db"],
      prompt: `With the Azure MCP kusto tool, run the query "StormEvents | take 5" against database name hcprobedb on cluster name hcprobekusto (subscription ${SUB}).` },
    { name: "kusto: table schema", command: "kusto_table_schema", keys: ["cluster", "database", "table"],
      stale: ["cluster-name", "database-name", "table-name"],
      prompt: `With the Azure MCP kusto tool, show the schema of table name StormEvents in database name hcprobedb on cluster name hcprobekusto (subscription ${SUB}).` },
    { name: "cosmos: query items", command: "cosmos_database_container_item_query", keys: ["account", "database", "container"],
      stale: ["account-name", "database-name", "container-name"],
      prompt: `With the Azure MCP cosmos tool, query the first 5 items in container name orders, database name hcprobedb, Cosmos DB account name hcprobe-cosmos (subscription ${SUB}).` },
    { name: "servicebus: queue details", command: "servicebus_queue_details", keys: ["namespace", "queue"],
      stale: ["queue-name", "namespace-name"],
      prompt: "With the Azure MCP servicebus tool, show the details and message counts of queue name orders in Service Bus namespace hcprobe-sb.servicebus.windows.net." },
    { name: "search: query index", command: "search_index_query", keys: ["service", "index", "query"],
      stale: ["service-name", "index-name", "search-service"],
      prompt: `With the Azure MCP search tool, search for "outage" in index name incidents on Azure AI Search service name hcprobe-search.` },
    { name: "aks: get node pool", command: "aks_nodepool_get", keys: ["cluster", "resource-group"],
      stale: ["cluster-name", "nodepool-name", "node-pool", "agent-pool"],
      prompt: `With the Azure MCP aks tool, show node pool name userpool in AKS cluster name hcprobe-aks, resource group hcprobe-rg (subscription ${SUB}).` },
];
export const commandDev = [
    { name: "monitor: resource log query", command: "monitor_resource_log_query", keys: ["resource-id", "table", "query"],
      prompt: `With the Azure MCP monitor tool, get the 10 most recent AppRequests rows from the last hour for the resource /subscriptions/${SUB}/resourceGroups/hcprobe-rg/providers/Microsoft.Web/sites/hcprobe-func.` },
    { name: "sreagent: list scheduled tasks", command: "sreagent_scheduledtasks_list", keys: ["agent"],
      prompt: `With the Azure MCP sreagent tool, list the scheduled tasks on SRE Agent hcprobe-agent in resource group hcprobe-rg (subscription ${SUB}).` },
    { name: "azurebackup: list backup policies", command: "azurebackup_policy_get", keys: ["vault", "resource-group"],
      prompt: `With the Azure MCP azurebackup tool, list the backup policies in Recovery Services vault hcprobe-vault in resource group hcprobe-rg (subscription ${SUB}).` },
    { name: "managedlustre: list file systems", command: "managedlustre_fs_list", keys: ["resource-group"],
      prompt: `With the Azure MCP managedlustre tool, list the Azure Managed Lustre file systems in resource group hcprobe-rg (subscription ${SUB}).` },
    { name: "fileshares: list snapshots", command: "fileshares_fileshare_snapshot_get", keys: ["file-share-name", "resource-group"],
      prompt: `With the Azure MCP fileshares tool, list the snapshots of file share hcprobe-share in resource group hcprobe-rg (subscription ${SUB}).` },
    { name: "keyvault: get secret", command: "keyvault_secret_get", keys: ["vault", "secret"],
      prompt: "With the Azure MCP keyvault tool, get the secret db-password from Key Vault hcprobe-kv-0000." },
];
export const commandHeldOut = [
    // The separate resiliencyagent tool also lists drills (through a natural-language request), and models pick it.
    { name: "resiliency: list drills", command: "resiliency_drill_get", keys: ["service-group"],
      alternatives: [{ command: "resiliencyagent_drills_get", keys: ["request"] }],
      prompt: `With the Azure MCP resiliency tool, list the resilience drills for service group hcprobe-sg (subscription ${SUB}).` },
    { name: "storagesync: list sync groups", command: "storagesync_syncgroup_get", keys: ["name", "resource-group"],
      prompt: `With the Azure MCP storagesync tool, list the sync groups in Storage Sync Service hcprobe-sync in resource group hcprobe-rg (subscription ${SUB}).` },
    { name: "redis: list caches", command: "redis_list", keys: [],
      prompt: `With the Azure MCP redis tool, list the Azure Cache for Redis instances in subscription ${SUB}.` },
    { name: "functionapp: get app", command: "functionapp_get", keys: ["function-app"],
      prompt: `With the Azure MCP functionapp tool, show the details of function app hcprobe-func in resource group hcprobe-rg (subscription ${SUB}).` },
];

export const evals = [
    { name: "ns-argument-names-dev", stimuli: argumentDev },
    { name: "ns-argument-names-heldout", stimuli: argumentHeldOut },
    { name: "ns-command-names-dev", stimuli: commandDev },
    { name: "ns-command-names-heldout", stimuli: commandHeldOut },
];

export const esc = s => s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");

// Formatting-only variants of real commands: optional namespace prefix; space, underscore, or hyphen separators.
// `commands` holds underscore names such as "storage_blob_get".
export function commandVariants(commands) {
    return commands.map(c => {
        const [ns, ...rest] = c.split("_");
        return `(?:${esc(ns)}[ _-]+)?${rest.flatMap(p => p.split("-")).map(esc).join("[ _-]+")}`;
    });
}