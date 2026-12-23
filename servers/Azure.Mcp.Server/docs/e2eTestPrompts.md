# Azure MCP End-to-End Test Prompts

This file contains prompts used for end-to-end testing to ensure each tool is invoked properly by MCP clients. The tables are organized by Azure MCP Server areas in alphabetical order, with Tool Names sorted alphabetically within each table.

The `Interaction` column describes whether a prompt can invoke its tool immediately:

- `none`: The prompt contains enough information for direct tool invocation.
- `clarification-required`: The user must provide missing command parameters.
- `context-required`: The user must provide an attachment, project, or other external context. This includes the deployment of Azure resources.
- `investigation-required`: Tool ownership or command routing requires investigation before this prompt can be evaluated reliably. See https://github.com/microsoft/mcp/issues/3266.

## Azure Data Manager for Energy

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| adme_health_check | Check health and authentication for ADME endpoint \<endpoint> and data partition \<data-partition> | none |
| adme_health_check | Check health for customer-hosted ADME endpoint \<endpoint> in tenant \<tenant> and data partition \<data-partition>, using resource application ID \<application-id> as the token audience | none |
| adme_schema_get | Get ADME schema for kind \<authority:source:entity-type:version> from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_schema_get | Show the fields, types, and structure of OSDU schema \<authority:source:entity-type:version> from ADME endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_schema_get | Retrieve the full JSON definition for OSDU schema \<authority:source:entity-type:version> from ADME endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_schema_list | List all shared Well schemas from ADME endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_schema_list | List the latest published SHARED OSDU schemas for entity type master-data--Well from ADME endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_schema_list | List DEVELOPMENT OSDU schemas from authority \<authority> and source \<source> in ADME endpoint \<endpoint> and data partition \<data-partition> | none |
| adme_storage_record_fetch | Fetch ADME records \<record-id-1> and \<record-id-2> from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_storage_record_fetch | Fetch the full content of ADME records <record-id-1>, <record-id-2>, and \<record-id-3> in one batch from endpoint \<endpoint> and data partition \<data-partition> | none |
| adme_storage_record_fetch | Fetch only attributes data.Name and data.Description for ADME records \<record-id-1> and \<record-id-2> from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_storage_record_fetch | Fetch ADME record \<record-id> with frame-of-reference conversion and report its conversion status and errors from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_storage_record_get | Get a OSDU record \<record-id> from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_storage_record_get | Get version \<record-version> of OSDU record \<record-id> from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_storage_record_get | Get only attributes data.WellID and data.Name from OSDU record \<record-id> at endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_storage_record_list | List ADME records of kind osdu:wks:master-data--Well:1.0.0 from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_storage_record_list | List the first 25 ADME record IDs for kind osdu:wks:master-data--Well:1.0.0 from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_storage_record_list | Continue listing ADME record IDs for kind osdu:wks:master-data--Well:1.0.0 using cursor \<cursor> from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_storage_record_list | Fetch up to 25 ADME record IDs on the next page using the previous nextCursor unchanged, keeping the same endpoint, data partition, kind, and authentication options | context-required |
| adme_storage_record_version_list | List all versions of ADME record \<record-id> from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_search | Search ADME records of kind osdu:wks:master-data--Well:1.0.0 matching indexed-field Lucene filter \<lucene-query> from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_search | Search ADME records matching \<lucene-query> across wildcard or multiple kinds osdu:wks:master-data--Well:* and osdu:wks:master-data--Wellbore:*, returning only id, kind, and data.Name, from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_search | Search more than 10000 ADME records across kind osdu:wks:master-data--Wellbore:* as a cursor-paginated point-in-time snapshot, returning id, kind, and data.Name, from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_search | Continue an ADME snapshot search using cursor <cursor>, resending the original kind osdu:wks:master-data--Wellbore:*, limit, and returned fields id, kind, and data.Name unchanged, from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_search | Continue the previous ADME cursor search using nextCursor unchanged as cursor and resend all original criteria; stop when nextCursor is absent | context-required |
| adme_search | Search more than 10000 ADME records using the cursor API with its search_after option for kind osdu:wks:master-data--Wellbore:*, returning only id and kind, from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_search | Search ADME records of kind osdu:wks:master-data--Well:1.0.0 inside bounding box <bounding-box>, sorted by id descending, from endpoint \<endpoint> in data partition \<data-partition> | none |
| adme_search | Query records as owner for kind osdu:wks:master-data--Well:1.0.0, highlighting <field>, from endpoint \<endpoint> in data partition \<data-partition> | none |

## Azure Advisor

Unused-resource examples cover Advisor Cost/IdleResources. Follow-ups require a resolved scope and selection; reuse existing results when they already answer the question. Remediation examples retrieve guidance, not execute cleanup.

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| advisor_metadata_get | Get the Advisor metadata for recommendation type id \<recommendation-type-id> | none |
| advisor_metadata_get | What does Advisor recommendation type \<recommendation-type-id> mean? | investigation-required |
| advisor_metadata_get | Show me the catalog details for Advisor recommendation type \<recommendation-type-id> | none |
| advisor_metadata_get | Get the German (de) metadata for Advisor recommendation type \<recommendation-type-id> | none |
| advisor_metadata_get | Get the Advisor metadata catalog entry for recommendation type <recommendation-type-id> and return its impact and category; do not list active recommendation records | investigation-required |
| advisor_metadata_get | When does Advisor recommendation type \<recommendation-type-id> retire? | investigation-required |
| advisor_metadata_get | Use Advisor recommendation metadata get to explain what recommendation type \<recommendation-type-id> means, including its description and recommended actions; do not query active recommendation records | none |
| advisor_metadata_list | List the Advisor recommendation metadata catalog | none |
| advisor_metadata_list | Retrieve the next page of the Advisor metadata catalog using the returned continuation token, keeping the language and filters unchanged | none |
| advisor_metadata_list | List Advisor recommendation metadata types applicable to virtual machines before deployment; use the metadata catalog, not active recommendation records | none |
| advisor_metadata_list | List high-impact Advisor metadata for microsoft.sql/servers/databases | none |
| advisor_metadata_list | Show the German metadata catalog for Advisor recommendations | none |
| advisor_metadata_list | List Advisor recommendation metadata types that include service-retirement details; search the metadata catalog, not active recommendation records | none |
| advisor_metadata_list | List Advisor metadata in the ServiceUpgradeAndRetirement subcategory | none |
| advisor_metadata_list | Search the Advisor recommendation metadata catalog for the service-retirement entry with tracking ID QNY1-HB8; do not query active recommendation records | none |
| advisor_metadata_list | List Advisor metadata catalog entries for service retirements on or after March 31, 2026; do not query active recommendation records | none |
| advisor_recommendation_list | List all recommendations in my subscription | none |
| advisor_recommendation_list | Show the next page of the selected Advisor recommendation type using its continuation token and the same scope, filters, ordering and page size | none |
| advisor_recommendation_list | List all resources for my selected idle-resource recommendation type, following continuation tokens without treating the 15-row display expansion as data retrieval | none |
| advisor_recommendation_list | List active Advisor recommendations in my subscription | none |
| advisor_recommendation_list | Show me Advisor recommendations in the subscription \<subscription> | none |
| advisor_recommendation_list | List individual active Azure Advisor recommendation records affecting resource named my-web-app in subscription \<subscription> | none |
| advisor_recommendation_list | List individual active Azure Advisor recommendation records in resource group \<resource-group> in subscription \<subscription> | none |
| advisor_recommendation_list | Show me high-impact Security recommendations in subscription \<subscription> | none |
| advisor_recommendation_list | Show me dismissed Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_list | Show me low-impact Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_list | List completed Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_list | List Azure Advisor recommendations with postponed status in subscription \<subscription> | none |
| advisor_recommendation_list | List Performance Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_list | Show High Availability Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_list | List Operational Excellence Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_list | List individual active Azure Advisor Cost recommendation records affecting storage accounts in subscription \<subscription> | none |
| advisor_recommendation_list | Return up to 10 individual medium-impact Azure Advisor Cost recommendation records in subscription \<subscription>; no priority ranking is needed | none |
| advisor_recommendation_list | Find individual active Azure Advisor recommendation records whose problem text mentions "right-size" in subscription \<subscription> | none |
| advisor_recommendation_list | List individual active Azure Advisor Security recommendation records in subscription \<subscription> | none |
| advisor_recommendation_list | List active Advisor recommendations with recommendation type ID 1d70919c-1a4a-4f79-8300-bb576c291e9d in subscription \<subscription> | none |
| advisor_recommendation_list | List Advisor recommendations using subscriptions ["\<subscription>"], recommendation-type-ids ["1d70919c-1a4a-4f79-8300-bb576c291e9d"], and resource-types ["Microsoft.Compute/virtualMachines"]; do not use singular aliases | none |
| advisor_recommendation_list | List Advisor recommendations in the ServiceUpgradeAndRetirement subcategory in subscription \<subscription> | none |
| advisor_recommendation_list | Show Advisor ZoneResiliency recommendations in subscription \<subscription> | none |
| advisor_recommendation_list | Show Advisor recommendations in the Reservations subcategory in subscription \<subscription> | none |
| advisor_recommendation_list | List individual active Azure Advisor recommendation records and affected resources for Service Health tracking ID QNY1-HB8 in subscription \<subscription> | none |
| advisor_recommendation_list | Show Advisor recommendations in subscription \<subscription> for Service Health tracking IDs QNY1-HB8 and 9G0V-_G8 | none |
| advisor_recommendation_list | Show active Azure Advisor service-retirement recommendations in subscription \<subscription> for Service Health tracking IDs QNY1-HB8, VN1S-1V8, and XV1P-9X8 whose retirement date is on or after September 19, 2026 | none |
| advisor_recommendation_list | List Advisor recommendations in subscription \<subscription> for Service Health tracking ID QNY1-HB8 without setting a subcategory | none |
| advisor_recommendation_list | List active Azure Advisor service-retirement recommendations in subscription \<subscription> whose retirement date is on or before March 31, 2027 | none |
| advisor_recommendation_list | Show active Azure Advisor service-retirement recommendations in subscription \<subscription> whose retirement date is after March 31, 2027 | none |
| advisor_recommendation_list | List active Azure Advisor service-retirement recommendations in subscription \<subscription> whose retirement date is on or after March 31, 2027 | none |
| advisor_recommendation_list | Show active Azure Advisor service-retirement recommendations in subscription \<subscription> whose retirement date is before March 31, 2027 | none |
| advisor_recommendation_list | List active Azure Advisor service-retirement recommendations in subscription \<subscription> whose retirement date is March 31, 2027 | none |
| advisor_recommendation_list | Find Advisor recommendations for resource \<resource-id> in subscription \<subscription> without metadata filters | none |
| advisor_recommendation_list | Search individual active Azure Advisor recommendation records whose problem text mentions "encryption" in subscription \<subscription> | none |
| advisor_recommendation_list | Show individual active Azure Advisor high-impact Security recommendation records affecting storage accounts in subscription \<subscription> | none |
| advisor_recommendation_list | List the top 5 individual active Azure Advisor Cost recommendation records affecting storage accounts whose problem text mentions "encryption" in subscription \<subscription> | none |
| advisor_recommendation_list | Find individual active Azure Advisor high-impact Security recommendation records whose problem text mentions "encryption" in subscription \<subscription> | none |
| advisor_recommendation_list | Find individual active Azure Advisor recommendation records for resource \<resource-id> matching Service Health tracking IDs QNY1-HB8 and 9G0V-_G8 in subscription \<subscription> | none |
| advisor_recommendation_list | Find active Advisor recommendations with recommendation type ID 1d70919c-1a4a-4f79-8300-bb576c291e9d matching Service Health tracking IDs QNY1-HB8 and 9G0V-_G8 in subscription \<subscription> | none |
| advisor_recommendation_list | List Cost recommendations with resource type Microsoft.Storage/storageAccounts, resource <resource-id>, search encryption, subcategory ZoneResiliency, and top 5 in subscription \<subscription> | investigation-required |
| advisor_recommendation_list | List Advisor recommendations for service group \<service-group> | none |
| advisor_recommendation_list | Show Advisor's unused-resource recommendations for service group \<service-group> | none |
| advisor_recommendation_list | List Cost Advisor recommendations for service group \<service-group> | none |
| advisor_recommendation_list | Show high-impact Advisor recommendations for service group \<service-group> | none |
| advisor_recommendation_list | Show High Availability Advisor recommendations for service group \<service-group> | none |
| advisor_recommendation_list | List postponed Advisor recommendations for service group \<service-group> | none |
| advisor_recommendation_list | Find Advisor recommendations for service group \<service-group> matching Service Health tracking ID QNY1-HB8 | none |
| advisor_recommendation_list | Show active service-retirement Advisor recommendations for service group \<service-group> whose retirement date is before March 31, 2027 | none |
| advisor_recommendation_list | Show dismissed recommendations of type \<recommendation-type-id> in subscription \<subscription>, with the signals behind their scores | none |
| advisor_recommendation_list | Show the resources affected by Advisor recommendation type \<recommendation-type-id> in service group \<service-group>, and include the signals behind their scores | none |
| advisor_recommendation_list | List Azure Advisor recommendation records and affected-resource details for recommendation type \<recommendation-type-id> in subscription \<subscription>, ordered by criticality, with available prioritization signals | none |
| advisor_recommendation_list | List Azure Advisor recommendation records for recommendation type \<recommendation-type-id> in subscription \<subscription>, ordered by criticality, without prioritization signals | none |
| advisor_recommendation_list | List Azure Advisor recommendation records for recommendation type \<recommendation-type-id> in subscription \<subscription>, with prioritization and signal output disabled | none |
| advisor_recommendation_list | List Azure Advisor Cost recommendation records and affected-resource details for recommendation type \<recommendation-type-id> in subscription \<subscription>, ordered by savings, with available prioritization signals | none |
| advisor_recommendation_list | List individual Azure Advisor recommendation records for the recommendation-type group selected from the summary, keeping the same scope and filters | context-required |
| advisor_recommendation_list | Show the resources affected by that cost recommendation in service group \<service-group>, largest savings first | context-required |
| advisor_recommendation_list | List Azure Advisor recommendation records and affected-resource details for recommendation type \<recommendation-type-id> in subscription \<subscription>, filtered to retirement dates before March 31, 2027 | none |
| advisor_recommendation_list | List postponed Azure Advisor recommendation records for recommendation type \<recommendation-type-id> in subscription \<subscription>, ordered by criticality | none |
| advisor_recommendation_list | List dismissed Azure Advisor recommendation records for recommendation type \<recommendation-type-id> in subscription \<subscription>, ordered by criticality | none |
| advisor_recommendation_list | List completed Azure Advisor recommendation records for recommendation type \<recommendation-type-id> in subscription \<subscription>, ordered by criticality | none |
| advisor_recommendation_list | List Azure Advisor Cost recommendation records and affected-resource details for recommendation type \<recommendation-type-id> in subscription \<subscription>, ordered by largest savings first | none |
| advisor_recommendation_list | List up to 10 Azure Advisor recommendation records and their affected-resource details for the selected recommendation type, keeping the same scope and filters | context-required |
| advisor_recommendation_list | Show up to 10 recommendation records and their affected-resource details for Advisor recommendation type \<recommendation-type-id> in service group \<service-group>, ordered by criticality | investigation-required |
| advisor_recommendation_list | Show affected resources for Advisor cost recommendation type \<recommendation-type-id> in subscription \<subscription>, largest savings first | none |
| advisor_recommendation_list | List unused-resource recommendations across subscriptions \<subscription-1> and \<subscription-2> | none |
| advisor_recommendation_list | List unused-resource recommendations in resource group \<resource-group> in subscription \<subscription> | none |
| advisor_recommendation_list | Show unused Storage resources in subscription \<subscription> with at least USD 100 in annual potential savings | none |
| advisor_recommendation_list | Show dismissed unused-resource recommendations in service group \<service-group> | none |
| advisor_recommendation_list | List individual Advisor recommendations in subscription \<subscription> whose metadata service family is Analytics | none |
| advisor_recommendation_prevalidate | Check whether unused resources for Advisor recommendation type \<recommendation-type-id> in service group \<service-group> are safe to delete | none |
| advisor_recommendation_prevalidate | Check deletion safety for resource \<resource-id> under Advisor recommendation type \<recommendation-type-id> in subscription \<subscription>, requiring 45 days of inactivity | none |
| advisor_recommendation_prevalidate | Are these selected unused resources safe to delete? | context-required |
| advisor_recommendation_prevalidate | Validate all 125 unused resources for Advisor recommendation type \<recommendation-type-id> in subscription \<subscription>; do not stop at 25 or 100 | none |
| advisor_recommendation_prevalidate | Recheck only the exact affected-resource ARM IDs in the previous result, without matching resource names | context-required |
| advisor_recommendation_summary | Summarize the key themes from my Advisor recommendations | none |
| advisor_recommendation_summary | What Azure resources am I paying for that are no longer being used? | clarification-required |
| advisor_recommendation_summary | For service group Trey Research Shared Services, what Azure resources am I paying for that are no longer being used? | none |
| advisor_recommendation_summary | How much could we save by deleting those unused resources? | context-required |
| advisor_recommendation_summary | Show me the top 10 medium-impact Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_summary | Show me the top 10 Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_summary | Show the top 5 Advisor recommendations for service group \<service-group> | none |
| advisor_recommendation_summary | Show unused-resource savings for service group /providers/Microsoft.Management/serviceGroups/\<service-group-id> in tenant \<tenant> | none |
| advisor_recommendation_summary | Show the prioritized Advisor recommendations for service group \<service-group> | none |
| advisor_recommendation_summary | Show prioritized high-impact Cost Advisor recommendations for service group \<service-group> | none |
| advisor_recommendation_summary | Show the top 3 unused-resource savings opportunities in service group \<service-group> | none |
| advisor_recommendation_summary | Summarize Advisor recommendations in subscription \<subscription> whose metadata service family is AI + Machine Learning | none |
| advisor_recommendation_summary | Prioritize Advisor recommendation types in service group \<service-group> whose metadata service family is Analytics | none |
| advisor_recommendation_summary | Which Advisor recommendations should I fix first in subscription \<subscription>? | none |
| advisor_recommendation_summary | Show the most critical Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_summary | Which Cost Advisor recommendations should I address first in subscription \<subscription>? | none |
| advisor_recommendation_summary | Which service-retirement Advisor recommendations should I prioritize in service group \<service-group>? | none |
| advisor_recommendation_summary | Show me the top actions I can take for my Advisor recommendations in subscription \<subscription> | none |
| advisor_recommendation_summary | What are the top Advisor actions I can take for service group \<service-group>? | none |
| advisor_recommendation_summary | Summarize the key themes from Advisor recommendations in service group \<service-group> | none |
| advisor_recommendation_summary | Give me an executive summary of my Azure Advisor recommendations | none |
| advisor_recommendation_summary | Give me an executive summary of Advisor recommendations for service group \<service-group> | none |
| advisor_recommendation_summary | What are the main themes across my active Advisor recommendations? | none |
| advisor_recommendation_summary | How many active Advisor recommendations do I have in each category? | none |
| advisor_recommendation_summary | How much could we save by deleting unused resources in subscription \<subscription>? | none |
| advisor_recommendation_summary | How much waste has accumulated since unused resources were flagged in subscription \<subscription>? | none |
| advisor_recommendation_summary | How much have we saved after cleaning up unused resources in service group \<service-group>? | clarification-required |
| advisor_recommendation_summary | Summarize completed Advisor recommendations by category in subscription \<subscription> | none |
| advisor_recommendation_summary | Show estimated savings from unused resources across subscriptions \<subscription-1> and \<subscription-2> | none |
| advisor_recommendation_summary | Report savings from unused resources deleted in July 2026 in subscription \<subscription>, as of August 1, 2026 UTC | none |
| advisor_recommendation_list | Show Advisor recommendations for resource types Microsoft.Compute/virtualMachines and Microsoft.Web/serverfarms in subscription \<subscription> | none |
| advisor_recommendation_summary | How many active Advisor recommendations are in each category for service group \<service-group>? | none |
| advisor_recommendation_summary | Break down my Advisor recommendations by impact | none |
| advisor_recommendation_summary | Break down Advisor recommendations in service group \<service-group> by impact | none |
| advisor_recommendation_summary | Show the distribution of my Advisor recommendations by business impact | none |
| advisor_recommendation_summary | Show the top 10 most common Advisor recommendation types | none |
| advisor_recommendation_summary | Show the top 10 most common Advisor recommendation types in service group \<service-group> | none |
| advisor_recommendation_summary | Which Advisor recommendation type occurs most often for resources in my subscription? | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to rank impacted Azure resource types by the count of High-impact recommendations; do not list individual recommendation records | none |
| advisor_recommendation_summary | Rank the Azure resource types with the most critical Advisor recommendations | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to count recommendations grouped by lifecycle status; do not list individual recommendation records | none |
| advisor_recommendation_summary | Break down Advisor recommendations in service group \<service-group> by lifecycle status | none |
| advisor_recommendation_summary | How many Advisor recommendations are new, completed, dismissed, or postponed? | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to count active recommendations grouped by metadata subcategory; do not list individual recommendation records | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to count active zone resiliency recommendations grouped by impacted resource type; do not list individual recommendation records | none |
| advisor_recommendation_summary | Count zone resiliency Advisor recommendations in service group \<service-group> by impacted resource type | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to count active service-retirement recommendations grouped by retirement date; do not list individual records | none |
| advisor_recommendation_summary | Group active service-retirement Advisor recommendations in service group \<service-group> by retirement date | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to count overdue active service-retirement recommendations; return a count rather than individual records | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to count active recommendations for services retiring on December 31, 2026 | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to count active service-retirement recommendations with retirement dates on or before December 31, 2026 | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to count active service-retirement recommendations with retirement dates on or after March 31, 2026 | none |
| advisor_recommendation_summary | Show the impact breakdown for Advisor recommendations affecting resource my-web-app | none |
| advisor_recommendation_summary | Use Advisor recommendation summary aggregation to group counts by impact for recommendations whose problem text mentions "encryption"; do not list individual records | none |
| advisor_recommendation_update | Mark Advisor recommendation \<recommendation-id> as completed in subscription \<subscription> | none |
| advisor_recommendation_update | Mark Advisor recommendation \<recommendation-id> as completed in service group \<service-group> | none |
| advisor_recommendation_update | After confirmation, postpone Advisor recommendation \<recommendation-id> in Service Group "Trey Research Shared Services" until \<future-date-time> | none |
| advisor_recommendation_update | Change Advisor recommendation \<recommendation-id> state to Completed for service group \<service-group> | none |
| advisor_recommendation_update | Mark Advisor recommendation \<recommendation-id> done for service group \<service-group> | none |
| advisor_recommendation_update | Dismiss Advisor recommendation \<recommendation-id> because the risk is acceptable in subscription \<subscription> | none |
| advisor_recommendation_update | Dismiss unused-resource recommendation \<recommendation-id> in subscription \<subscription> because we are keeping the resource | none |
| advisor_recommendation_update | Dismiss Advisor recommendation \<recommendation-id> because the risk is acceptable in service group \<service-group> | none |
| advisor_recommendation_update | Ignore Advisor recommendation \<recommendation-id> because the risk is acceptable for service group \<service-group> | none |
| advisor_recommendation_update | Set Advisor recommendation \<recommendation-id> status to Dismissed in subscription \<subscription> | none |
| advisor_recommendation_update | Postpone Advisor recommendation \<recommendation-id> until \<future-date-time-with-offset> in subscription \<subscription> | none |
| advisor_recommendation_update | Postpone unused-resource recommendations \<recommendation-id-1> and \<recommendation-id-2> in service group \<service-group> until \<future-date-time-with-offset> | none |
| advisor_recommendation_update | Dismiss unused-resource recommendations \<recommendation-id-1> and \<recommendation-id-2> in subscription \<subscription> because we use an alternative solution | none |
| advisor_recommendation_update | Mark unused-resource recommendation \<recommendation-id> as completed in subscription \<subscription> after cleanup | none |
| advisor_recommendation_update | Reactivate unused-resource recommendation \<recommendation-id> in service group \<service-group> | none |
| advisor_recommendation_update | Postpone those unused-resource recommendations until \<future-date-time-with-offset> | context-required |
| advisor_recommendation_update | Postpone Advisor recommendation \<recommendation-id> until \<future-date-time-with-offset> in service group \<service-group> | none |
| advisor_recommendation_update | Postpone these selected Advisor recommendation IDs \<id1>, \<id2> together in subscription \<subscription> until \<future-date-time-with-offset>, with one batch approval | context-required |
| advisor_recommendation_update | Dismiss selected Advisor recommendation IDs \<id1>, \<id2> in service group \<service-group> because the risk is acceptable, and report each result | context-required |
| advisor_recommendation_update | Snooze Advisor recommendation \<recommendation-id> until \<future-date-time-with-offset> in subscription \<subscription> | none |
| advisor_recommendation_update | Reactivate Advisor recommendation \<recommendation-id> in subscription \<subscription> | none |
| advisor_recommendation_update | Reactivate Advisor recommendation \<recommendation-id> in service group \<service-group> | none |
| advisor_recommendation_update | Reopen completed Advisor recommendation \<recommendation-id> in subscription \<subscription> | none |
| advisor_recommendation_update | Reset Advisor recommendation \<recommendation-id> to New in service group \<service-group> | none |
| advisor_recommendation_update | Update the customer state of Advisor recommendation \<recommendation-id> in subscription \<subscription> | none |
| advisor_insight_list | Show pre-aggregated Azure Advisor insight KPIs for service group \<service-group> | none |
| advisor_insight_list | Show pre-aggregated Azure Advisor insight KPIs for subscription \<subscription> | none |
| advisor_insight_list | List Azure Advisor insights across all accessible Service Groups and subscriptions without specifying a scope | none |
| advisor_insight_list | Show IdleResources insights for service group \<service-group>, including idle resource counts and potential savings in USD | none |
| advisor_insight_list | How many idle resources exist in service group \<service-group>, and what is their potential savings amount in USD? | none |
| advisor_insight_list | Show ZonalResiliency insight coverage percentages for service group \<service-group> | none |
| advisor_insight_list | Get the ServiceRetirement insight for service group \<service-group>, including Day 1 baseline exposure, current remaining exposure, and exposure reduction percentage | none |
| advisor_insight_list | Get the ServiceRetirement insight for subscription \<subscription>, including Day 1 baseline exposure, current remaining exposure, and exposure reduction percentage | none |
| advisor_insight_list | How much has subscription \<subscription>'s service retirement exposure reduced or increased since its Day 1 baseline count? | none |
| advisor_insight_list | How much has service group \<service-group>'s service retirement exposure reduced or increased since its Day 1 baseline count? | none |
| advisor_insight_list | Compare accessible subscriptions by current remaining service retirement exposure using pre-aggregated Advisor insights | none |
| advisor_insight_list | Compare accessible Service Groups by current remaining service retirement backlog using pre-aggregated Advisor insights | none |
| advisor_insight_list | Which accessible subscriptions or Service Groups have reached 100 percent service retirement exposure reduction with zero remaining exposure? | none |
| advisor_insight_list | List Azure Advisor insights with the default limit of 50 results | none |
| advisor_insight_list | List Azure Advisor insights with the maximum limit of 500 results | none |
| advisor_insight_list | Show Advisor insights for subscription \<subscription>, including each insight's name, domain, scope type and ID, last updated time, and typed KPI values with units for USD amounts | none |
| advisor_insight_list | Show pre-aggregated Advisor insight KPIs for service group \<service-group>, not individual resources, recommendation records, or recommendation summaries | none |
| advisor_remediation_get | Get the remediation package for Advisor recommendation type id \<recommendation-type-id> | none |
| advisor_remediation_get | Show cleanup steps and scripts for unused-resource recommendation type \<recommendation-type-id> | investigation-required |
| advisor_remediation_get | Show cleanup guidance for those unused disks | context-required |
| advisor_remediation_get | Fix or remediate the Advisor recommendation type id <recommendation-type-id>? | none |
| advisor_remediation_get | Show me the remediation steps for Advisor recommendation type id \<recommendation-type-id> | investigation-required |
| advisor_remediation_get | Show me the remediation actions for recommendation type id \<recommendation-type-id> | none |
| advisor_remediation_get | Give me the CLI and PowerShell scripts to remediate recommendation type id \<recommendation-type-id> | none |
| advisor_remediation_get | Use Advisor remediation get for recommendation type id \<recommendation-type-id> and return its ARM template and Bicep remediation artifacts; do not apply or list recommendations | none |
| advisor_remediation_get | Use Advisor remediation get for recommendation type id \<recommendation-type-id> and return its Terraform remediation artifact; do not apply or list recommendations | none |
| advisor_remediation_get | Resolve or remediate Advisor recommendation type id <recommendation-type-id>? | investigation-required |
| advisor_remediation_get | Get the Advisor remediation package for recommendation type id <recommendation-type-id> and return its step-by-step remediation instructions | none |
| advisor_remediation_get | Give me a ready-to-run script to remediate recommendation type id \<recommendation-type-id> | none |
| advisor_remediation_get | Get the executable automation artifacts to remediate recommendation type id \<recommendation-type-id> | none |
| advisor_remediation_get | Get the deployment artifacts to fix Advisor recommendation type id \<recommendation-type-id> | none |
| advisor_remediation_get | Is remediating recommendation type id \<recommendation-type-id> destructive or reversible? | investigation-required |
| advisor_remediation_get | Get the Advisor remediation package for recommendation type id <recommendation-type-id> and return its post-remediation verification checks | none |
| advisor_remediation_get | Get the Azure CLI commands to remediate recommendation type id \<recommendation-type-id> | investigation-required |
| advisor_servicegroupintelligence_get | Give me the status of my service group commerce | none |
| advisor_servicegroupintelligence_get | How is the Advisor status of service group commerce calculated? | none |
| advisor_servicegroupintelligence_get | Give me the status of all service groups | none |
| advisor_servicegroupintelligence_get | Retrieve the next page of Service Group status with the returned continuation token, keeping the tenant, filters and page size unchanged | none |
| advisor_servicegroupintelligence_get | Which mission critical service groups need attention? | none |
| advisor_servicegroupintelligence_get | Which service groups are at risk? | none |
| advisor_servicegroupintelligence_get | Show me the tier 0 service groups that are in critical status | none |
| advisor_servicegroupintelligence_get | Use Advisor servicegroupintelligence get to show the status and criticality of service group <Service-group-name> | none |

## Foundry IQ (Azure AI Search)

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| search_knowledge_base_get | List all knowledge bases in the Azure AI Search service \<service-name> | none |
| search_knowledge_base_get | List the knowledge bases in my Foundry IQ service \<service-name> | none |
| search_knowledge_base_get | Show me the knowledge bases in the Azure AI Search service \<service-name> | none |
| search_knowledge_base_get | List all knowledge bases in the search service \<service-name> | none |
| search_knowledge_base_get | Show me the knowledge bases in the search service \<service-name> | none |
| search_knowledge_base_get | Get the details of knowledge base \<agent-name> in the Azure AI Search service \<service-name> | none |
| search_knowledge_base_get | Show me the knowledge base \<agent-name> in search service \<service-name> | none |
| search_knowledge_base_retrieve | Run a retrieval with knowledge base \<agent-name> in Azure AI Search service \<service-name> for the query \<query> | none |
| search_knowledge_base_retrieve | Ask knowledge base \<agent-name> in search service \<service-name> to retrieve information about \<query> | none |
| search_knowledge_base_retrieve | Run a retrieval with knowledge base \<agent-name> in search service \<service-name> for the query \<query> | none |
| search_knowledge_base_retrieve | Ask knowledge base \<agent-name> in search service \<service-name> to retrieve information about \<query> | none |
| search_knowledge_base_retrieve | Query knowledge base \<agent-name> in search service \<service-name> about \<query> | none |
| search_knowledge_base_retrieve | Search knowledge base \<agent-name> in Azure AI Search service \<service-name> for \<query> | none |
| search_knowledge_base_retrieve | What does knowledge base \<agent-name> in search service \<service-name> know about \<query> | none |
| search_knowledge_base_retrieve | Find information about \<query> using knowledge base \<agent-name> in search service \<service-name> | none |
| search_knowledge_base_retrieve | Query knowledge base \<agent-name> in search service \<service-name> about \<query> and include source document fields so I can cite the original sources | none |
| search_knowledge_base_retrieve | Query knowledge base \<agent-name> in search service \<service-name> about \<query> with references but without source document fields | none |
| search_knowledge_source_get | List all knowledge sources in the Azure AI Search service \<service-name> | none |
| search_knowledge_source_get | Show me the knowledge sources in the Azure AI Search service \<service-name> | none |
| search_knowledge_source_get | List all knowledge sources in the search service \<service-name> | none |
| search_knowledge_source_get | Show me the knowledge sources in the search service \<service-name> | none |
| search_knowledge_source_get | Get the details of knowledge source \<source-name> in the Azure AI Search service \<service-name> | none |
| search_knowledge_source_get | Show me the knowledge source \<source-name> in search service \<service-name> | none |
| search_index_get | Show me the details of the index \<index-name> in Cognitive Search service \<service-name> | none |
| search_index_get | List all indexes in the Cognitive Search service \<service-name> | none |
| search_index_get | Show me the indexes in the Cognitive Search service \<service-name> | none |
| search_index_query | Search for instances of \<search_term> in the index \<index-name> in Cognitive Search service \<service-name> | none |
| search_index_query | Search the index \<index-name> in Cognitive Search service \<service-name> for \<search_term> using the simple query syntax | none |
| search_index_query | Run a semantic query for \<search_term> against the index \<index-name> in Cognitive Search service \<service-name> | none |
| search_index_query | Run a semantic query for \<search_term> against index \<index-name> in Cognitive Search service \<service-name> using semantic configuration \<semantic-configuration> | none |
| search_service_list | List all Cognitive Search services in my subscription | none |
| search_service_list | List my Foundry IQ resources | none |
| search_service_list | List my Foundry IQ services in subscription \<subscription> | none |
| search_service_list | Show me the Cognitive Search services in my subscription | none |
| search_service_list | Show me my Cognitive Search services | none |

## Azure AI Services Speech

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| speech_stt_recognize | Convert this audio file to text using Azure Speech Services | context-required |
| speech_stt_recognize | Recognize speech from my audio file with language detection | context-required |
| speech_stt_recognize | Transcribe speech from audio file <file_path> with profanity filtering | context-required |
| speech_stt_recognize | Convert speech to text from audio file <file_path> using endpoint \<endpoint> | context-required |
| speech_stt_recognize | Transcribe the audio file <file_path> in Spanish language | context-required |
| speech_stt_recognize | Convert speech to text with detailed output format from audio file <file_path> | context-required |
| speech_stt_recognize | Recognize speech from <file_path> with phrase hints for better accuracy | context-required |
| speech_stt_recognize | Transcribe audio using multiple phrase hints: "Azure", "cognitive services", "machine learning" | clarification-required |
| speech_stt_recognize | Convert speech to text with comma-separated phrase hints: "Azure, cognitive services, API" | clarification-required |
| speech_stt_recognize | Transcribe audio with raw profanity output from file <file_path> | context-required |
| speech_tts_synthesize | Convert text to speech and save to output.wav | clarification-required |
| speech_tts_synthesize | Synthesize speech from "Hello, welcome to Azure" and save to welcome.wav | none |
| speech_tts_synthesize | Generate speech audio from text "Hello world" using Azure Speech Services | none |
| speech_tts_synthesize | Convert text to speech with Spanish language and save to spanish-audio.wav | clarification-required |
| speech_tts_synthesize | Synthesize speech with voice en-US-JennyNeural from text "Azure AI Services" | none |
| speech_tts_synthesize | Create MP3 audio file from text "Welcome to Azure" with high quality format | none |
| speech_tts_synthesize | Generate speech with custom voice model using endpoint ID \<endpoint-id> | clarification-required |
| speech_tts_synthesize | Convert text to OGG/Opus format audio file | clarification-required |
| speech_tts_synthesize | Synthesize long text content to audio file with streaming | clarification-required |
| speech_tts_synthesize | Create audio file from text in French language with appropriate voice | clarification-required |

## Azure App Configuration

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| appconfig_account_list | List all App Configuration stores in my subscription | none |
| appconfig_account_list | Show me the App Configuration stores in my subscription | none |
| appconfig_account_list | Show me my App Configuration stores | none |
| appconfig_kv_delete | Delete the key <key_name> in App Configuration store <app_config_store_name> | none |
| appconfig_kv_get | List all key-value settings in App Configuration store <app_config_store_name> | none |
| appconfig_kv_get | Show me the key-value settings in App Configuration store <app_config_store_name> | none |
| appconfig_kv_get | List all key-value settings with key name starting with 'prod-' in App Configuration store <app_config_store_name> | none |
| appconfig_kv_get | Show the content for the key <key_name> in App Configuration store <app_config_store_name> | none |
| appconfig_kv_lock_set | Lock the key <key_name> in App Configuration store <app_config_store_name> | none |
| appconfig_kv_lock_set | Unlock the key <key_name> in App Configuration store <app_config_store_name> | none |
| appconfig_kv_set | Set the key <key_name> in App Configuration store <app_config_store_name> to \<value> | none |

## Azure App Lens

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| applens_resource_diagnose | Please help me diagnose issues with my app using app lens | clarification-required |
| applens_resource_diagnose | Use app lens to check why my app is slow? | clarification-required |
| applens_resource_diagnose | What does app lens say is wrong with my service? | clarification-required |

## Azure App Service

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| appservice_database_add | Add database connection <connection_string> to my app service <app_name> for database <database_name> in resource group <resource_group> | none |
| appservice_database_add | Configure SQL Server database <database_name> for app service <app_name> with connection string <connection_string> in resource group <resource_group> | none |
| appservice_database_add | Add MySQL database <database_name> to app service <app_name> using connection <connection_string> in resource group <resource_group> | none |
| appservice_database_add | Add PostgreSQL database <database_name> to app service <app_name> using connection <connection_string> in resource group <resource_group> | none |
| appservice_database_add | Connect CosmosDB database <database_name> using connection string <connection_string> to app service <app_name> in resource group <resource_group> | none |
| appservice_database_add | Add database connection <connection_string> for database <database_name> on server <database_server> to app service <app_name> in resource group <resource_group> | none |
| appservice_database_add | Add database connection string for <database_name> to app service <app_name> using connection string <connection_string> in resource group <resource_group> | none |
| appservice_database_add | Connect database <database_name> to my app service <app_name> using connection string <connection_string> in resource group <resource_group> | none |
| appservice_database_add | Set up database <database_name> for app service <app_name> with connection string <connection_string> under resource group <resource_group> | none |
| appservice_database_add | Configure database <database_name> for app service <app_name> with the connection string <connection_string> in resource group <resource_group> | none |
| appservice_webapp_diagnostic_diagnose | Use Azure App Service diagnostics to diagnose web app \<webapp> in resource group <resource_group> with detector <detector_name> | investigation-required |
| appservice_webapp_diagnostic_diagnose | Use Azure App Service diagnostics to diagnose web app \<webapp> in resource group <resource_group> with detector <detector_name> between <start_time> and <end_time> with interval \<interval> | investigation-required |
| appservice_webapp_diagnostic_list | List the Azure App Service diagnostic detectors for web app \<webapp> in resource group <resource_group> | investigation-required |
| appservice_webapp_change-state | Start the web app \<app> in resource group <resource_group> | none |
| appservice_webapp_change-state | Stop the web app \<app> in resource group <resource_group> | none |
| appservice_webapp_change-state | Restart the web app \<app> in resource group <resource_group> | none |
| appservice_webapp_change-state | Soft restart the web app \<app> in resource group <resource_group> waiting for restart to complete | none |
| appservice_webapp_get | List the web apps in my subscription | none |
| appservice_webapp_get | Show me the web apps in my resource group <resource_group> | investigation-required |
| appservice_webapp_get | Get the details for web app \<webapp> in resource group <resource_group> | none |
| appservice_webapp_get | Get app service details for \<app-service-resource-id> | none |
| appservice_webapp_deployment_get | List the deployments for web app \<webapp> in resource group <resource_group> | none |
| appservice_webapp_deployment_get | Get the deployment \<deployment-id> for web app \<webapp> in resource group <resource_group> | none |
| appservice_webapp_settings_get-appsettings | List the application settings for web app \<webapp> in resource group <resource_group> | none |
| appservice_webapp_settings_get-appsettings | Get the application settings for web app \<webapp> in resource group <resource_group> | none |
| appservice_webapp_settings_update-appsettings | Add application setting \<setting-name> with \<setting-value> to web app \<webapp> in resource group <resource_group> | none |
| appservice_webapp_settings_update-appsettings | Set application setting \<setting-name> with \<setting-value> to web app \<webapp> in resource group <resource_group> | none |
| appservice_webapp_settings_update-appsettings | Delete application setting \<setting-name> from web app \<webapp> in resource group <resource_group> | none |

## Azure Application Insights

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| applicationinsights_recommendation_list | List code optimization recommendations across my Application Insights components | none |
| applicationinsights_recommendation_list | Show me code optimization recommendations for all Application Insights resources in my subscription | none |
| applicationinsights_recommendation_list | List profiler recommendations for Application Insights in resource group <resource_group_name> | none |
| applicationinsights_recommendation_list | List Application Insights code optimization recommendations for improving application performance | none |

## Azure Backup

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| azurebackup_backup_status | Check backup status for resource <resource_id> in location \<location> | investigation-required |
| azurebackup_backup_status | What is the backup status of <resource_id> in location \<location> in my subscription? | investigation-required |
| azurebackup_container_get | Look up storage account <storage_account_name> in RSV vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_container_get | Is container <container_name> registered in vault <vault_name> under resource group <resource_group>? | investigation-required |
| azurebackup_container_get | Get the RSV protection container details for storage account <storage_account_name> in vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_container_refresh | Refresh backup containers on vault <vault_name> in resource group <resource_group> to discover new Azure File share storage accounts | investigation-required |
| azurebackup_container_refresh | Trigger container discovery on Recovery Services vault <vault_name> under resource group <resource_group> so the vault picks up newly authorized storage accounts | investigation-required |
| azurebackup_container_refresh | Kick off backup container refresh on vault <vault_name> in resource group <resource_group> before registering my storage account for Azure Files backup | investigation-required |
| azurebackup_container_refresh | Refresh Azure VM backup containers on Recovery Services vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_container_register | Register storage account <storage_account> with Recovery Services vault <vault_name> in resource group <resource_group> as an Azure File share backup container | investigation-required |
| azurebackup_container_register | Onboard my storage account <storage_account> for Azure Files backup on vault <vault_name> under resource group <resource_group> without acquiring a storage account lock | investigation-required |
| azurebackup_disasterrecovery_enable-crr | Enable cross-region restore on GRS-enabled Recovery Services vault <vault_name> in resource group <resource_group> with vault-type rsv | investigation-required |
| azurebackup_disasterrecovery_enable-crr | Turn on cross-region restore for GRS-enabled DPP backup vault <vault_name> under resource group <resource_group> with vault-type dpp | investigation-required |
| azurebackup_governance_find-unprotected | Find unprotected resources of type <resource_type> in my subscription | investigation-required |
| azurebackup_governance_find-unprotected | Show me Azure resources that are not backed up for resource type <resource_type> | investigation-required |
| azurebackup_governance_find-unprotected | Find unprotected SQL databases and file shares discovered by backup vaults in my subscription | investigation-required |
| azurebackup_governance_find-unprotected | Find all resources and sub-resources in resource group <resource_group> that are not protected by Azure Backup | investigation-required |
| azurebackup_governance_immutability | Configure immutability state Unlocked with type AsPerPolicy on vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_governance_immutability | Set immutability to Unlocked with policy-based type on vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_governance_immutability | Enable time-based immutability on vault <vault_name> with 90 days retention in resource group <resource_group> | investigation-required |
| azurebackup_governance_soft-delete | Turn on soft delete with 14 day retention on Azure Backup vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_governance_soft-delete | Enable soft delete with 30 days retention for vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_governance_soft-delete | Set soft delete state to AlwaysOn with 14 days retention for vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_job_get | Get backup job <job_id> from vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_job_get | Show me the status of backup job <job_id> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_job_get | Get the backup job with resource ID <job_resource_id> from vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_operation_get | Get asynchronous operation <operation_id> at vault scope for Recovery Services vault <vault_name> in resource group <resource_group> and subscription <subscription> | none |
| azurebackup_operation_get | Check operation <operation_id> for protected item <protected_item> in container <container> and Azure fabric of RSV vault <vault_name>, resource group <resource_group>, subscription <subscription> and tenant <tenant> | none |
| azurebackup_operation_get | Show the status and actual job IDs, if any, for RSV operation <operation_id> in vault <vault_name>, resource group <resource_group> and subscription <subscription>; do not treat the operation ID as a job | none |
| azurebackup_policy_create | Create a backup policy named <policy_name> for AzureIaasVM in vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_policy_create | Set up a new backup policy called <policy_name> for AzureFileShare workload in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_create | Create an Enhanced VM backup policy <policy_name> with hourly schedule every 4 hours starting 08:00 for 12 hours in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_create | Create a weekly VM policy <policy_name> on Mondays at 03:00 with 8 weekly, 12 monthly, 5 yearly retention and archive after 90 days in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_create | Create a SQL backup policy <policy_name> with weekly full on Sundays at 02:00, differential on Wednesdays, and 60-minute log frequency in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_create | Create an Azure Disk backup policy <policy_name> with daily, weekly, and monthly retention tiers and vault tier copy enabled in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_update | Update backup policy <policy_name> in vault <vault_name> in resource group <resource_group> to change the schedule time to 04:00 | investigation-required |
| azurebackup_policy_update | Modify the daily retention to 60 days for backup policy <policy_name> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_update | Update Daily VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group> with comma-separated schedule times 02:00,14:00, reconciling all retention times and leaving schedule-specific limits to Azure | investigation-required |
| azurebackup_policy_update | Add a weekly retention of 4 weeks on Sundays to backup policy <policy_name> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_update | Add a monthly retention of 12 months on the 1st of every month to backup policy <policy_name> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_update | Add a yearly retention of 5 years on the first Sunday of January to backup policy <policy_name> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_update | For existing Enhanced Hourly VM policy <policy_name> with a 12-hour window in RSV vault <vault_name> under resource group <resource_group>, change only the hourly interval to 6 hours, preserving the window start, duration, retention, and tags | investigation-required |
| azurebackup_policy_update | For existing Enhanced Hourly VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>, change only the hourly window start to 08:00, preserving its interval and duration | investigation-required |
| azurebackup_policy_update | For existing Enhanced Hourly VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>, override its time zone with India Standard Time and set the hourly window start to 08:00 local, converted to 02:30 UTC, preserving interval and duration | investigation-required |
| azurebackup_policy_update | For existing Enhanced Hourly VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>, change only the hourly window duration to 24 hours, preserving its interval and start | investigation-required |
| azurebackup_policy_update | Change existing Enhanced Daily VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group> to Hourly every 4 hours starting 08:00 for a 12-hour window, asserting Enhanced subtype and keeping existing positive daily retention | investigation-required |
| azurebackup_policy_update | Update existing Enhanced VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group> to 7 days of instant recovery retention and instant recovery resource-group prefix restorecache, preserving the existing suffix and all omitted settings | investigation-required |
| azurebackup_policy_update | Set snapshot consistency to CrashConsistent for VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>, leaving schedule and retention unchanged | investigation-required |
| azurebackup_policy_update | Restore default ApplicationConsistent snapshot behavior for VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_update | Set archive mode TierAfter with archive after 90 days for VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>, preserving other policy settings | investigation-required |
| azurebackup_policy_update | Set archive mode TierRecommended without archive days for VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_update | Enable recommended archive tiering using smart-tier true for VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>, without supplying archive mode or days | investigation-required |
| azurebackup_policy_update | Disable archive tiering explicitly using smart-tier false for VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>, preserving unrelated settings | investigation-required |
| azurebackup_policy_update | Merge policy tags environment=test,owner=team into VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>, preserving all unmentioned tags and schedule and retention fields | investigation-required |
| azurebackup_policy_update | Change Standard Daily VM policy <policy_name> with positive daily retention in RSV vault <vault_name> under resource group <resource_group> to Weekly on Sunday at 03:00 with explicit weekly retention of 8 weeks on Sunday and instant recovery retention of 5 days, removing daily retention and preserving monthly and yearly tiers | investigation-required |
| azurebackup_policy_update | Negative test: change Standard Daily VM policy <policy_name> with instant recovery retention of 2 days in RSV vault <vault_name> under resource group <resource_group> to Weekly on Sunday with explicit weekly retention of 8 weeks on Sunday, omitting instant recovery retention; expect rejection suggesting --instant-rp-retention-days 5 without silently changing the existing value | investigation-required |
| azurebackup_policy_update | Change Weekly VM policy <policy_name> with no daily retention in RSV vault <vault_name> under resource group <resource_group> to Daily at 03:00 and supply daily retention of 30 days, preserving existing long-term tiers | investigation-required |
| azurebackup_policy_update | Negative test: assert Enhanced subtype on existing Standard VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>; expect rejection, not subtype migration | investigation-required |
| azurebackup_policy_update | Negative test: request archive mode CopyOnExpiry for RSV VM policy <policy_name> in vault <vault_name> under resource group <resource_group>; expect rejection because update accepts TierAfter or TierRecommended | investigation-required |
| azurebackup_policy_update | Negative test: switch Daily VM policy <policy_name> with positive daily retention to Weekly on Sunday in RSV vault <vault_name> under resource group <resource_group> without explicit weekly retention weeks and days; expect rejection rather than silent removal of daily retention | investigation-required |
| azurebackup_policy_update | Negative test: switch Weekly VM policy <policy_name> with no daily retention to Daily at 03:00 in RSV vault <vault_name> under resource group <resource_group> without supplying daily retention; expect rejection | investigation-required |
| azurebackup_policy_update | Negative test: set instant recovery retention to 10 days on Standard Daily VM policy <policy_name> in RSV vault <vault_name> under resource group <resource_group>; expect rejection explaining Standard policies allow 1-5 days | investigation-required |
| azurebackup_policy_get | Get backup policy <policy_name> from vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_policy_get | Show me the details of backup policy <policy_name> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_policy_get | Show the full schedule, retention, and tiering details for backup policy <policy_name> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_protectableitem_inquire | Inquire the registered storage account <storage_account> on vault <vault_name> in resource group <resource_group> to discover Azure File shares available for backup | investigation-required |
| azurebackup_protectableitem_inquire | Discover file shares in backup container <container_name> on Recovery Services vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_protectableitem_list | List protectable items in vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_protectableitem_list | Show me all items that can be backed up in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_container_list-available | List storage accounts available for registration as Azure File share backup containers in vault <vault_name> and resource group <resource_group> | investigation-required |
| azurebackup_container_list-available | Show available Azure File share backup containers for Recovery Services vault <vault_name> | investigation-required |
| azurebackup_protecteditem_get | Get protected item details for <item_name> in vault <vault_name> and resource group <resource_group> | investigation-required |
| azurebackup_protecteditem_get | Show backup status of protected item <item_name> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_protecteditem_get | Show the current workload-specific inclusion or exclusion settings and all protected-item properties for <item_name> in vault <vault_name> and resource group <resource_group> | investigation-required |
| azurebackup_protecteditem_get | Get the backup protection details for virtual machine <vm_name> in Recovery Services vault <vault_name> and resource group <resource_group> | investigation-required |
| azurebackup_protecteditem_protect | Enable backup protection for <item_name> using policy <policy_name> in vault <vault_name> and resource group <resource_group> | investigation-required |
| azurebackup_protecteditem_protect | Start protecting my Azure VM by enabling backup on <item_name> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_protecteditem_protect | Protect AKS cluster <cluster_id> with policy <policy_name> in vault <vault_name> and resource group <resource_group>, including cluster-scoped resources | investigation-required |
| azurebackup_protecteditem_protect | Protect VM <item_name> in vault <vault_name> under resource group <resource_group> using policy <policy_name> and back up only data disks with LUNs 0,1 | investigation-required |
| azurebackup_protecteditem_protect | Enable selective disk backup on VM <item_name> in vault <vault_name> under resource group <resource_group> excluding all attached data disks so only the OS disk is protected | investigation-required |
| azurebackup_protecteditem_update-protection | Change the backup policy attached to VM <item_name> in vault <vault_name> under resource group <resource_group> to <policy_name> | investigation-required |
| azurebackup_protecteditem_update-protection | Update the selective disk configuration on VM <item_name> in vault <vault_name> under resource group <resource_group> to exclude LUNs 0,2 | investigation-required |
| azurebackup_protecteditem_update-protection | Reset the disk exclusion settings for the protected VM <item_name> in vault <vault_name> and resource group <resource_group> | investigation-required |
| azurebackup_protecteditem_undelete | Restore a soft-deleted backup item for datasource <datasource_id> in vault <vault_name> and resource group <resource_group> | investigation-required |
| azurebackup_protecteditem_undelete | Undelete the accidentally deleted backup for VM <datasource_id> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_recoverypoint_get | Get recovery points for protected item <item_name> in vault <vault_name> and resource group <resource_group> | investigation-required |
| azurebackup_recoverypoint_get | List available recovery points for <item_name> in vault <vault_name> under resource group <resource_group> | investigation-required |
| azurebackup_recoverypoint_get | List recovery points for virtual machine <vm_name> in Recovery Services vault <vault_name> and resource group <resource_group> | investigation-required |
| azurebackup_resourceguard_create | Create a Resource Guard named <resource_guard> in resource group <resource_group> in region \<location> | investigation-required |
| azurebackup_resourceguard_create | Set up a new MUA Resource Guard called <resource_guard> in \<location> under resource group <resource_group> excluding operations deleteProtection,updatePolicy | investigation-required |
| azurebackup_resourceguard_create | Create Resource Guard <resource_guard> in \<location> under resource group <resource_group> with tags env=prod,team=backup | investigation-required |
| azurebackup_resourceguard_delete | Delete Resource Guard <resource_guard> from resource group <resource_group> | investigation-required |
| azurebackup_resourceguard_delete | Remove the Resource Guard <resource_guard> in resource group <resource_group> | investigation-required |
| azurebackup_resourceguard_delete | Delete the MUA Resource Guard <resource_guard> from resource group <resource_group> | investigation-required |
| azurebackup_resourceguard_get | Get Resource Guard <resource_guard> in resource group <resource_group> | investigation-required |
| azurebackup_resourceguard_get | List all Resource Guards in resource group <resource_group> | investigation-required |
| azurebackup_resourceguard_get | Show me every MUA Resource Guard in my subscription | investigation-required |
| azurebackup_security_configure-encryption | Configure customer-managed key encryption on vault <vault_name> in resource group <resource_group> using key <key_name> from key vault <key_vault_uri> with system-assigned identity | investigation-required |
| azurebackup_security_configure-encryption | Enable CMK encryption on vault <vault_name> using user-assigned identity <identity_id> and key <key_name> from <key_vault_uri> | investigation-required |
| azurebackup_security_configure-encryption | Set up customer-managed encryption for backup vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_security_enable-mua | Enable multi-user authorization on vault <vault_name> in resource group <resource_group> with resource guard <resource_guard_id> | investigation-required |
| azurebackup_security_enable-mua | Link Resource Guard <resource_guard_id> to backup vault <vault_name> in resource group <resource_group> to enable MUA | investigation-required |
| azurebackup_security_enable-mua | Turn on MUA for DPP backup vault <vault_name> in resource group <resource_group> using Resource Guard <resource_guard_id> | investigation-required |
| azurebackup_security_disable-mua | Disable multi-user authorization on vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_security_disable-mua | Turn off MUA on backup vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_security_disable-mua | Unlink the Resource Guard from vault <vault_name> in resource group <resource_group> and disable MUA | investigation-required |
| azurebackup_vault_create | Create a Recovery Services vault named <vault_name> in resource group <resource_group> in region \<location> with vault-type 'rsv' | investigation-required |
| azurebackup_vault_create | Create Recovery Services vault <vault_name> in <resource_group> in \<location>, but do not modify it if it already exists | investigation-required |
| azurebackup_vault_create | Create Backup vault <vault_name> with vault-type 'dpp' in <resource_group> in \<location>, rejecting the request if the vault exists | investigation-required |
| azurebackup_vault_create | Create Recovery Services vault <vault_name> in <resource_group> in \<location> with public network access disabled | investigation-required |
| azurebackup_vault_create | Create Recovery Services vault <vault_name> in <resource_group> in \<location> and explicitly enable public network access for this test deployment | investigation-required |
| azurebackup_vault_create | Create Recovery Services vault <vault_name> in <resource_group> in \<location> with locally redundant storage | investigation-required |
| azurebackup_vault_create | Set up a new backup vault called <vault_name> in \<location> under resource group <resource_group> with vault-type 'dpp' | investigation-required |
| azurebackup_vault_get | Get details of Recovery Services vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_get | Show me information about Azure Backup vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_get | Get the managed identity details, including principal ID, tenant ID, and attached user-assigned identities, for backup vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_get | Show the identity type and attached user-assigned identity resource IDs for Data Protection backup vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_get | Show the full security posture of vault <vault_name> in resource group <resource_group> including soft delete, immutability, encryption, and MUA | investigation-required |
| azurebackup_vault_get | Get vault <vault_name> in resource group <resource_group> and include all extended posture fields | investigation-required |
| azurebackup_vault_get | Get details of the backup vault with resource ID <vault_resource_id> | investigation-required |
| azurebackup_vault_update | Update Azure Backup vault <vault_name> in resource group <resource_group> to enable soft delete | investigation-required |
| azurebackup_vault_update | Change the identity type of Azure Backup vault <vault_name> in resource group <resource_group> to SystemAssigned | investigation-required |
| azurebackup_vault_update | Attach user-assigned managed identity <identity_id> to Recovery Services vault <vault_name> in resource group <resource_group> by setting identity type to UserAssigned | investigation-required |
| azurebackup_vault_update | Disable public network access on Recovery Services vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_update | Change the storage redundancy of Recovery Services vault <vault_name> in resource group <resource_group> to zone-redundant | investigation-required |
| azurebackup_vault_privateendpoint_create | Create a Private Endpoint named <pe_name> on Recovery Services vault <vault_name> in resource group <resource_group> using subnet <subnet_id> and auto-approve it | investigation-required |
| azurebackup_vault_privateendpoint_create | Provision a Private Endpoint <pe_name> for vault <vault_name> in resource group <resource_group> connected to subnet <subnet_id> with group-id AzureBackup | investigation-required |
| azurebackup_vault_privateendpoint_create | Set up private connectivity for Recovery Services vault <vault_name> in resource group <resource_group> by creating Private Endpoint <pe_name> in subnet <subnet_id> | investigation-required |
| azurebackup_vault_privateendpoint_create | Create Private Endpoint <pe_name> for vault <vault_name> in resource group <resource_group> in subnet <subnet_id> and link it to private DNS zone <dns_zone_id> | investigation-required |
| azurebackup_vault_privateendpoint_get | List all Private Endpoint Connections on Recovery Services vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_privateendpoint_get | Get Private Endpoint Connection <pe_name> on vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_privateendpoint_get | Show me the Private Endpoints attached to Recovery Services vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_privateendpoint_delete | Delete Private Endpoint Connection <pe_name> from Recovery Services vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_privateendpoint_delete | Remove the vault-side private endpoint connection <pe_name> on vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_privateendpoint_delete | Detach Private Endpoint <pe_name> from Recovery Services vault <vault_name> in resource group <resource_group> | investigation-required |
| azurebackup_vault_privateendpoint_approve-reject | Approve pending Private Endpoint Connection <pe_name> on Recovery Services vault <vault_name> in resource group <resource_group> with action approve | investigation-required |
| azurebackup_vault_privateendpoint_approve-reject | Reject Private Endpoint Connection <pe_name> on Recovery Services vault <vault_name> in resource group <resource_group> with action reject and description "Not authorized" | investigation-required |
| azurebackup_vault_privateendpoint_approve-reject | Respond to the pending private link connection <pe_name> on Recovery Services vault <vault_name> in resource group <resource_group> by approving it | investigation-required |

## Azure CLI

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| extension_cli_generate | What's the Azure CLI command for getting a storage account's details? | none |
| extension_cli_generate | List all virtual machines in my subscription using Azure CLI | none |
| extension_cli_generate | Show me the details of the storage account <account_name> using Azure CLI commands | none |
| extension_cli_install | How to install azd | none |
| extension_cli_install | What is Azure Functions Core tools and how to install it | none |

## Azure Container Apps

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| containerapps_list | List all Azure Container Apps in my subscription | none |
| containerapps_list | Show me my Azure Container Apps | none |
| containerapps_list | List container apps in resource group <resource_group_name> | none |
| containerapps_list | Show me the container apps in resource group <resource_group_name> | none |

## Azure Container Registry (ACR)

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| acr_registry_list | List all Azure Container Registries in my subscription | none |
| acr_registry_list | Show me my Azure Container Registries | none |
| acr_registry_list | Show me the container registries in my subscription | none |
| acr_registry_list | List container registries in resource group <resource_group_name> | none |
| acr_registry_list | Show me the container registries in resource group <resource_group_name> | none |
| acr_registry_repository_list | List all container registry repositories in my subscription | none |
| acr_registry_repository_list | Show me my container registry repositories | none |
| acr_registry_repository_list | List repositories in the container registry <registry_name> | none |
| acr_registry_repository_list | Show me the repositories in the container registry <registry_name> | none |

## Azure Communication Services

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| communication_email_send | Send an email to \<email-address> with subject \<subject> | clarification-required |
| communication_email_send | Send an email from my communication service to \<email-address> | clarification-required |
| communication_email_send | Send HTML-formatted email to \<email-address> with subject \<subject> | clarification-required |
| communication_email_send | Send email with CC to \<email-address-1> and \<email-address-2> | clarification-required |
| communication_email_send | Send email to multiple recipients: <email-address-1>, \<email-address-2> | clarification-required |
| communication_email_send | Send email with reply-to address set to \<email-address> | clarification-required |
| communication_email_send | Send an email with BCC recipients | clarification-required |
| communication_sms_send | Send an SMS message to \<phone-number> saying "Hello" | clarification-required |
| communication_sms_send | Send SMS to \<phone-number-2> from \<phone-number-1> with message "Test message" | clarification-required |
| communication_sms_send | Send SMS to multiple recipients: <phone-number-1>, \<phone-number-2> | clarification-required |
| communication_sms_send | Send SMS with delivery reporting enabled | clarification-required |
| communication_sms_send | Send SMS message with custom tracking tag "campaign1" | clarification-required |
| communication_sms_send | Send broadcast SMS to \<phone-number-1> and \<phone-number-2> saying "Urgent notification" | clarification-required |
| communication_sms_send | Send SMS from my communication service to \<phone-number-1> | clarification-required |
| communication_sms_send | Send an SMS with delivery receipt tracking | clarification-required |

## Azure Compute

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| compute_vm_create | Create a new Linux VM named \<vm-name> in resource group \<resource-group-name> | clarification-required |
| compute_vm_create | Create a virtual machine with Standard_D2s_v5 size in \<resource-group-name> | clarification-required |
| compute_vm_create | Create a Windows VM with password authentication in resource group \<resource-group-name> | clarification-required |
| compute_vm_create | Create VM \<vm-name> in \<location> with SSH key authentication | clarification-required |
| compute_vm_create | Deploy a new VM with a 128GB Premium SSD OS disk in resource group \<resource-group-name> | clarification-required |
| compute_vm_create | Create a VM with Standard_E4s_v3 size and no public IP in \<resource-group-name> | clarification-required |
| compute_vm_create | Create Linux VM \<vm-name> using SSH public key content 'ssh-ed25519 AAAAC3...' in \<resource-group-name> | none |
| compute_vm_get | List Azure Compute virtual machine resources across my subscription; use the Compute VM inventory rather than a generic Resource Graph query | none |
| compute_vm_get | Show me all VMs in my subscription | none |
| compute_vm_get | Get the Azure Compute virtual machine inventory for my subscription | none |
| compute_vm_get | Use Azure Compute VM get inventory to list all virtual machines in resource group \<resource-group-name>; the get operation lists VMs, so do not invent a VM list command or use generic resource listing | none |
| compute_vm_get | Show me VMs in resource group \<resource-group-name> | none |
| compute_vm_get | List the Azure virtual machines in resource group \<resource-group-name> | none |
| compute_vm_get | Get details for virtual machine \<vm-name> in resource group \<resource-group-name> | none |
| compute_vm_get | Show me virtual machine \<vm-name> in resource group \<resource-group-name> | none |
| compute_vm_get | What are the details of VM \<vm-name> in resource group <resource-group-name>? | none |
| compute_vm_get | Get virtual machine \<vm-name> with instance view in resource group \<resource-group-name> | none |
| compute_vm_get | Show me VM \<vm-name> with runtime status in resource group \<resource-group-name> | none |
| compute_vm_get | Use Azure Compute VM get with instance view to read the current power state of virtual machine \<vm-name> in resource group \<resource-group-name>; do not invoke a power-state mutation | none |
| compute_vm_get | Get VM \<vm-name> status and provisioning state in resource group \<resource-group-name> | none |
| compute_vm_get | Show me the current status of VM \<vm-name> | none |
| compute_vm_update | Add tags to VM \<vm-name> in resource group \<resource-group-name> | clarification-required |
| compute_vm_update | Set the environment=production tag on Azure virtual machine \<vm-name> | none |
| compute_vm_update | Update VM \<vm-name> to enable boot diagnostics in resource group \<resource-group-name> | none |
| compute_vm_update | Change the size of VM \<vm-name> to Standard_D4s_v3 | none |
| compute_vm_delete | Delete VM \<vm-name> in resource group \<resource-group-name> | none |
| compute_vm_delete | Remove virtual machine \<vm-name> from resource group \<resource-group-name> | none |
| compute_vm_delete | Destroy VM \<vm-name> in resource group \<resource-group-name> | none |
| compute_vm_delete | Force delete VM \<vm-name> in resource group \<resource-group-name> using force-deletion | none |
| compute_vm_delete | Delete VM \<vm-name> that does not exist in resource group \<resource-group-name> | none |
| compute_vm_power-state | Power on and start VM \<vm-name> in resource group \<resource-group-name> | none |
| compute_vm_power-state | Stop the running virtual machine \<vm-name> and power it off in resource group \<resource-group-name> | none |
| compute_vm_power-state | Deallocate VM \<vm-name> in resource group \<resource-group-name> to release compute resources while keeping the VM | none |
| compute_vm_power-state | Restart VM \<vm-name> in resource group \<resource-group-name> | none |
| compute_vm_power-state | Stop VM \<vm-name> in resource group \<resource-group-name> and skip the OS shutdown | investigation-required |
| compute_vm_power-state | Start VM \<vm-name> in resource group \<resource-group-name> without waiting for completion | none |
| compute_vm_power-state | Power off and shut down VM \<vm-name> in resource group \<resource-group-name> | none |
| compute_vm_power-state | Deallocate and power off VM \<vm-name> to stop billing for compute resources while preserving the VM | none |
| compute_vmss_create | Create a virtual machine scale set named \<vmss-name> in resource group \<resource-group-name> | none |
| compute_vmss_create | Create a VMSS with 3 instances in \<resource-group-name> | clarification-required |
| compute_vmss_create | Deploy a virtual machine scale set with Rolling upgrade policy and 5 instances | clarification-required |
| compute_vmss_create | Create Linux VMSS with SSH authentication in \<resource-group-name> | none |
| compute_vmss_create | Create scale set \<vmss-name> using SSH public key content 'ssh-ed25519 AAAAC3...' in \<resource-group-name> | none |
| compute_vmss_get | List all virtual machine scale sets in my subscription | none |
| compute_vmss_get | List virtual machine scale sets in resource group \<resource-group-name> | none |
| compute_vmss_get | List Azure Compute virtual machine scale sets in resource group <resource-group-name>; return scale sets rather than individual virtual machines | none |
| compute_vmss_get | Get details for virtual machine scale set \<vmss-name> in resource group \<resource-group-name> | none |
| compute_vmss_get | Show me VMSS \<vmss-name> in resource group \<resource-group-name> | none |
| compute_vmss_get | Show me instance \<instance-id> of VMSS \<vmss-name> in resource group \<resource-group-name> | none |
| compute_vmss_get | What is the status of instance \<instance-id> in scale set <vmss-name>? | none |
| compute_vmss_update | Update the capacity of scale set \<vmss-name> to 10 | none |
| compute_vmss_update | Enable automatic OS upgrades on VMSS \<vmss-name> | none |
| compute_vmss_update | Change upgrade policy to Rolling for \<vmss-name> | none |
| compute_vmss_update | Add tags to scale set \<vmss-name> in resource group \<resource-group-name> | clarification-required |
| compute_vmss_delete | Delete scale set \<vmss-name> in resource group \<resource-group-name> | none |
| compute_vmss_delete | Remove VMSS \<vmss-name> from resource group \<resource-group-name> | none |
| compute_vmss_delete | Destroy virtual machine scale set \<vmss-name> in resource group \<resource-group-name> | none |
| compute_vmss_delete | Force delete VMSS \<vmss-name> in resource group \<resource-group-name> using force-deletion | none |
| compute_vmss_delete | Delete scale set \<vmss-name> that does not exist in resource group \<resource-group-name> | none |
| compute_disk_get | List Azure Compute managed disk resources across my subscription; use the Compute disk inventory rather than a generic Resource Graph query | none |
| compute_disk_get | Use Azure Compute managed disk get inventory to list all managed disks in resource group \<resource-group>; the get operation lists disks, so do not invent a disk list command or use generic resource listing | none |
| compute_disk_get | Get details of disk \<disk-name> in resource group \<resource-group> | none |
| compute_disk_get | Use Azure Compute managed disk get inventory to list managed disk sizes in resource group \<resource-group>; do not invent a disk list command or use generic resource listing | none |
| compute_disk_get | Use Azure Compute managed disk get inventory to list managed disks across my subscription; do not use Resource Graph or invent a disk list command | none |
| compute_disk_get | Get information about disk \<disk-name> | none |
| compute_disk_create | Create a 128 GB managed disk named \<disk-name> in resource group \<resource-group> | none |
| compute_disk_create | Create a new Premium_LRS disk called \<disk-name> in resource group \<resource-group> with 256 GB | none |
| compute_disk_create | Create a managed disk \<disk-name> in resource group \<resource-group> in eastus | none |
| compute_disk_create | Create a disk from snapshot \<snapshot-resource-id> in resource group \<resource-group> | none |
| compute_disk_create | Create a managed disk \<disk-name> in resource group \<resource-group> from blob \<blob-uri> | none |
| compute_disk_create | Create a 64 GB Standard_LRS Linux disk named \<disk-name> in resource group \<resource-group> in zone 1 | none |
| compute_disk_create | Create a managed disk \<disk-name> in resource group \<resource-group> with tags env=prod team=infra | none |
| compute_disk_create | Create a 128 GB Premium_LRS disk named \<disk-name> in resource group \<resource-group> with performance tier P30 | none |
| compute_disk_create | Create a disk \<disk-name> in resource group \<resource-group> with customer-managed encryption using disk encryption set \<disk-encryption-set-id> | none |
| compute_disk_create | Create a managed disk from gallery image version \<image-version-resource-id> in resource group \<resource-group> | none |
| compute_disk_create | Create a data disk from LUN 0 of gallery image version \<image-version-resource-id> in resource group \<resource-group> | none |
| compute_disk_create | Create a disk ready for upload named \<disk-name> in resource group \<resource-group> with upload size 20972032 bytes | none |
| compute_disk_create | Create an Azure managed disk named \<disk-name> in resource group \<resource-group> as a Trusted Launch upload disk with UploadWithSecurityData type and TrustedLaunch security type | none |
| compute_disk_create | Create an UltraSSD_LRS disk named \<disk-name> in resource group \<resource-group> with 256 GB, 10000 IOPS, and 500 MBps throughput | none |
| compute_disk_create | Create a shared managed disk named \<disk-name> in resource group \<resource-group> with 512 GB and max shares set to 3 | none |
| compute_disk_create | Create a managed disk \<disk-name> in resource group \<resource-group> with network access policy DenyAll and disk access \<disk-access-resource-id> | none |
| compute_disk_create | Create a 128 GB managed disk named \<disk-name> in resource group \<resource-group> with on-demand bursting enabled | none |
| compute_disk_create | Create a managed disk \<disk-name> in resource group \<resource-group> with encryption type EncryptionAtRestWithPlatformAndCustomerKeys | none |
| compute_disk_create | Create a V2 hypervisor generation disk named \<disk-name> in resource group \<resource-group> with 128 GB | none |
| compute_disk_delete | Delete the managed disk \<disk-name> in resource group \<resource-group> | none |
| compute_disk_delete | Remove managed disk \<disk-name> from resource group \<resource-group> | none |
| compute_disk_delete | Delete disk \<disk-name> in resource group \<resource-group> in my subscription | none |
| compute_disk_update | Update disk \<disk-name> in resource group \<resource-group> to 256 GB | none |
| compute_disk_update | Change the SKU of disk \<disk-name> to Premium_LRS | none |
| compute_disk_update | Resize disk \<disk-name> in resource group \<resource-group> to 512 GB | none |
| compute_disk_update | Update disk \<disk-name> to enable bursting | none |
| compute_disk_update | Set the max shares on disk \<disk-name> in resource group \<resource-group> to 2 | none |
| compute_disk_update | Change the network access policy of disk \<disk-name> to DenyAll | none |
| compute_disk_update | Update disk \<disk-name> in resource group \<resource-group> with tags env=staging | none |
| compute_disk_update | Set the IOPS limit on ultra disk \<disk-name> in resource group \<resource-group> to 10000 | none |
| compute_disk_update | Update the throughput of disk \<disk-name> in resource group \<resource-group> to 500 MBps | none |
| compute_disk_update | Change the performance tier of disk \<disk-name> in resource group \<resource-group> to P40 | none |
| compute_disk_update | Update disk \<disk-name> in resource group \<resource-group> to use disk encryption set \<disk-encryption-set-id> | none |
| compute_disk_update | Change the encryption type of disk \<disk-name> in resource group \<resource-group> to EncryptionAtRestWithPlatformAndCustomerKeys | investigation-required |
| compute_disk_update | Set disk access on disk \<disk-name> in resource group \<resource-group> to \<disk-access-resource-id> with network access policy AllowPrivate | none |
| compute_disk_update | Update disk \<disk-name> to Standard_LRS SKU with 512 GB size and tags env=dev | none |

## Azure Confidential Ledger

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| confidentialledger_entries_append | Append an entry to my ledger <ledger_name> with data {"key": "value"} | none |
| confidentialledger_entries_append | Write a tamper-proof entry to ledger <ledger_name> containing {"transaction": "data"} | none |
| confidentialledger_entries_append | Append {"hello": "from mcp"} to my confidential ledger <ledger_name> in collection <collection_id> | none |
| confidentialledger_entries_append | Create an immutable ledger entry in <ledger_name> with content {"audit": "log"} | none |
| confidentialledger_entries_append | Write an entry to confidential ledger <ledger_name> | none |
| confidentialledger_entries_get | Get entry from Confidential Ledger for transaction <transaction_id> on ledger <ledger_name> | none |
| confidentialledger_entries_get | Get transaction <transaction_id> from ledger <ledger_name> | none |

## Azure Cosmos DB

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| cosmos_list | List all cosmosdb accounts in my subscription | none |
| cosmos_list | Show me my cosmosdb accounts | none |
| cosmos_list | Show me the cosmosdb accounts in my subscription | none |
| cosmos_list | List all the cosmosdb accounts in resource group <resource_group> | none |
| cosmos_list | List all the databases in the cosmosdb account <account_name> | none |
| cosmos_list | List all the databases in the cosmosdb account <account_name> in resource group <resource_group> | none |
| cosmos_list | Show me the databases in the cosmosdb account <account_name> | none |
| cosmos_list | List all the containers in the database <database_name> for the cosmosdb account <account_name> | none |
| cosmos_list | Show me the containers in the database <database_name> for the cosmosdb account <account_name> | none |
| cosmos_database_container_item_query | Show me the items that contain the word <search_term> in the container <container_name> in the database <database_name> for the cosmosdb account <account_name> | none |
| cosmos_database_container_item_get | Get the document with id <document_id> from container <container_name> in database <database_name> of the cosmosdb account <account_name> | none |
| cosmos_database_container_item_get | Find the document <document_id> in container <container_name> from database <database_name> of the cosmosdb account <account_name> using partition key <partition_key> | none |
| cosmos_database_container_item_list-recent | Show me the 15 most recent documents in container <container_name> of database <database_name> in cosmosdb account <account_name> | none |
| cosmos_database_container_item_list-recent | Get the latest documents from <container_name> in <database_name> for cosmosdb account <account_name> | none |
| cosmos_database_container_item_text-search | Search documents in container <container_name> from database <database_name> of the cosmosdb account <account_name> where <search_property> contains "<search_phrase>" | none |
| cosmos_database_container_item_text-search | Run a full-text search for the word "<search_phrase>" against property <search_property> in container <container_name> of database <database_name> for cosmosdb account <account_name> | none |
| cosmos_database_container_item_vector-search | Find documents similar to "<text_to_search>" in container <container_name> of database <database_name> in cosmosdb account <account_name> using vector property <vector_property> with Azure OpenAI endpoint \<endpoint> and deployment \<deployment> | context-required |
| cosmos_database_container_item_vector-search | Show me the top \<count> documents in container <container_name> of database <database_name> for cosmosdb account <account_name> most similar to "<text_to_search>" using vector property <vector_property>, embedding deployment \<deployment> at endpoint \<endpoint> with <embedding_dimensions> dimensions, and project only <properties_to_select> | context-required |
| cosmos_database_container_schema_infer | Infer the schema of container <container_name> in database <database_name> for cosmosdb account <account_name> | none |
| cosmos_database_container_schema_infer | Sample <sample_size> documents from container <container_name> in database <database_name> of the cosmosdb account <account_name> and tell me the property names and types | none |

## Azure Optimization

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| optimization_recommendation_list | Show me the top cost-saving recommendations for my subscription | investigation-required |
| optimization_recommendation_list | What are my cost optimization recommendations? | none |
| optimization_recommendation_list | Show cost optimization recommendations across all my accessible subscriptions | none |
| optimization_recommendation_alternatives | Show me alternative resize options for the VM <resource_id> | none |
| optimization_recommendation_alternatives | What other SKUs could I resize <resource_id> to, excluding AMD processors? | none |
| optimization_recommendation_explain | Explain the recommendation <recommendation_type_id> for resource <resource_id> and show its utilization | none |
| optimization_recommendation_explain | Why is <resource_id> recommended for resizing to <target_sku>? | none |

## Azure Data Explorer

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| kusto_cluster_get | Show me the details of the Data Explorer cluster <cluster_name> | none |
| kusto_cluster_list | List all Data Explorer clusters in my subscription | none |
| kusto_cluster_list | Show me my Data Explorer clusters | none |
| kusto_cluster_list | Show me the Data Explorer clusters in my subscription | none |
| kusto_database_list | List all databases in the Data Explorer cluster <cluster_name> | none |
| kusto_database_list | Show me the databases in the Data Explorer cluster <cluster_name> | none |
| kusto_query | Show me all items that contain the word <search_term> in the Data Explorer table <table_name> in cluster <cluster_name> | none |
| kusto_query | Run `print value=1` three times in database <database_name> at cluster URI <cluster_uri> using the same server session and report each call's elapsed time | none |
| kusto_sample | Show me a data sample from the Data Explorer table <table_name> in cluster <cluster_name> | none |
| kusto_table_list | List all tables in the Data Explorer database <database_name> in cluster <cluster_name> | none |
| kusto_table_list | Show me the tables in the Data Explorer database <database_name> in cluster <cluster_name> | none |
| kusto_table_schema | Show me the schema for table <table_name> in the Data Explorer database <database_name> in cluster <cluster_name> | none |

## Azure Database for MySQL

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| mysql_list | List all MySQL servers in my subscription | none |
| mysql_list | Show me my MySQL servers | none |
| mysql_list | Show me the MySQL servers in my subscription | none |
| mysql_list | List all MySQL databases in server \<server> | none |
| mysql_list | Show me the MySQL databases in server \<server> | none |
| mysql_list | List all tables in the MySQL database \<database> in server \<server> | none |
| mysql_list | Show me the tables in the MySQL database \<database> in server \<server> | none |
| mysql_database_query | Show me all items that contain the word \<search_term> in the MySQL database \<database> in server \<server> | none |
| mysql_server_config_get | Show me the configuration of MySQL server \<server> | none |
| mysql_server_param_get | Show me the value of connection timeout in seconds in my MySQL server \<server> | none |
| mysql_server_param_set | Set connection timeout to 20 seconds for my MySQL server \<server> | none |
| mysql_table_schema_get | Show me the schema of table \<table> in the MySQL database \<database> in server \<server> | none |

## Azure NetApp Files

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| netappfiles_account_create | Create an Azure NetApp Files account named \<account> in \<location> in resource group \<resource_group> | none |
| netappfiles_account_create | Create a NetApp Files account called \<account> in location \<location> in resource group \<resource_group> | none |
| netappfiles_account_get | Get the Azure NetApp Files account named \<account> in resource group \<resource_group> | none |
| netappfiles_account_get | Show me details for NetApp Files account \<account> in resource group \<resource_group> | none |
| netappfiles_account_get | Get the Azure NetApp Files accounts in resource group \<resource_group> | none |
| netappfiles_account_get | Show me details for NetApp Files accounts in resource group \<resource_group> | none |
| netappfiles_account_update | Set the tags on Azure NetApp Files account \<account> in resource group \<resource_group> to {"environment":"production"} | none |
| netappfiles_pool_create | Create a 4 TiB Premium capacity pool named \<pool> in Azure NetApp Files account \<account> in resource group \<resource_group> | none |
| netappfiles_pool_create | Create an Azure NetApp Files capacity pool called \<pool> with Flexible service level, Manual QoS, and 128 MiB/s custom throughput in account \<account> | none |
| netappfiles_pool_get | Get capacity pool \<pool> from Azure NetApp Files account \<account> in resource group \<resource_group> | none |
| netappfiles_pool_get | Show me the configuration and provisioning state of NetApp Files capacity pool \<pool> in account \<account> | none |
| netappfiles_pool_update | Resize Azure NetApp Files capacity pool \<pool> in account \<account> to 8 TiB | none |
| netappfiles_pool_update | Set the tags on NetApp Files capacity pool \<pool> in account \<account> to {"environment":"production"} | none |

## Azure Database for PostgreSQL

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| postgres_list | List all PostgreSQL servers in my subscription | none |
| postgres_list | Show me my PostgreSQL servers | none |
| postgres_list | Show me the PostgreSQL servers in my subscription | none |
| postgres_list | List all PostgreSQL databases in server \<server> | none |
| postgres_list | Show me the PostgreSQL databases in server \<server> | none |
| postgres_list | List all tables in the PostgreSQL database \<database> in server \<server> | none |
| postgres_list | Show me the tables in the PostgreSQL database \<database> in server \<server> | none |
| postgres_list | List all tables in the \<schema> schema of the PostgreSQL database \<database> in server \<server> | none |
| postgres_database_query | Show me all items that contain the word \<search_term> in the PostgreSQL database \<database> in server \<server> | none |
| postgres_server_config_get | Show me the configuration of PostgreSQL server \<server> | none |
| postgres_server_param_get | Show me if the parameter my PostgreSQL server \<server> has replication enabled | none |
| postgres_server_param_set | Enable replication for my PostgreSQL server \<server> | none |
| postgres_table_schema_get | Show me the schema of table \<table> in the PostgreSQL database \<database> in server \<server> | none |

## Azure Deploy

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| deploy_app_logs_get | Show me the log of the application deployed by azd | context-required |
| deploy_architecture_diagram_generate | Generate the Azure architecture diagram for this application | context-required |
| deploy_iac_rules_get | Give me the IaC rules for deploying this application to Azure Container Apps using Azure CLI and Bicep | none |
| deploy_pipeline_guidance_get | Generate a CI/CD pipeline using GitHub Actions workflow to deploy my application to Azure with best practices | context-required |
| deploy_plan_get | Generate an Azure deployment plan for this project using Azure CLI and IaC templates | context-required |

## Azure Device Provisioning Service

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| deviceprovisioning_service_get | Get details for Device Provisioning Service <service_name> in resource group <resource_group_name> | none |
| deviceprovisioning_service_get | Show the configuration of DPS instance <service_name> in subscription <subscription_id> | none |
| deviceprovisioning_service_get | Retrieve the ID scope, allocation policy, endpoints, and linked IoT Hubs for DPS instance <service_name> | none |
| deviceprovisioning_device_diagnose | Diagnose why registration <registration_id> failed in DPS <service_name> and explain the error code and recommended next actions | none |
| deviceprovisioning_device_diagnose | Device <registration_id> is stuck assigning in DPS <service_name>; diagnose the current stored state without changing anything | none |
| deviceprovisioning_device_diagnose | Diagnose whether registration <registration_id> in DPS <service_name> was assigned to the expected IoT Hub <iot_hub_hostname> | none |
| deviceprovisioning_device_diagnose | Diagnose registration <registration_id> as an IoT Hub reconnect journey and avoid unnecessary DPS reprovisioning advice | none |
| deviceprovisioning_device_diagnose | Diagnose registration <registration_id> and assess whether enrollment group <enrollment_group_id> is configuration-ready without claiming DPS selected it | none |
| deviceprovisioning_device_diagnose | Build a redacted customer escalation package for failed DPS registration <registration_id> using the available stored evidence | none |
| deviceprovisioning_onboarding_validate | Validate the existing DPS individual enrollment <registration_id> in service <service_name> and explain blockers or unverified conditions | none |
| deviceprovisioning_onboarding_validate | Check whether enrollment group <enrollment_group_id> is consistently configured with the linked IoT Hubs in DPS <service_name> | none |
| deviceprovisioning_onboarding_validate | Compare this public device certificate chain with the selected DPS enrollment and explain compatibility limitations | none |
| deviceprovisioning_onboarding_validate | Validate these 10 X.509 devices against enrollment group <enrollment_group_id> in DPS <service_name> before production rollout | context-required |
| deviceprovisioning_onboarding_status | Show the current provisioning status of these 10 registration IDs in DPS <service_name> | context-required |
| deviceprovisioning_onboarding_status | Which devices in this DPS test cohort are assigned, still assigning, failed, or missing? | context-required |
| deviceprovisioning_onboarding_status | Verify whether this device cohort was assigned to the expected IoT Hub <iot_hub_name> | context-required |

## Azure Device Registry

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| deviceregistry_namespace_list | List all Device Registry namespaces in my subscription | none |
| deviceregistry_namespace_list | Show me the Device Registry namespaces in subscription \<subscription> | none |
| deviceregistry_namespace_list | List Device Registry namespaces in resource group <resource_group_name> | none |
| deviceregistry_namespace_list | What Device Registry namespaces do I have in my Azure subscription? | none |

## Azure Event Grid

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| eventgrid_events_publish | Publish an event to Event Grid topic <topic_name> using <event_schema> with the following data <event_data> | none |
| eventgrid_events_publish | Publish event to my Event Grid topic <topic_name> with the following events <event_data> | none |
| eventgrid_events_publish | Send an event to Event Grid topic <topic_name> in resource group <resource_group_name> with <event_data> | none |
| eventgrid_topic_list | List all Event Grid topics in my subscription | none |
| eventgrid_topic_list | Show me the Event Grid topics in my subscription | none |
| eventgrid_topic_list | List all Event Grid topics in subscription \<subscription> | none |
| eventgrid_topic_list | List all Event Grid topics in resource group <resource_group_name> in subscription \<subscription> | none |
| eventgrid_subscription_list | Show me all Event Grid subscriptions for topic <topic_name> | none |
| eventgrid_subscription_list | List Event Grid subscriptions for topic <topic_name> in subscription \<subscription> | none |
| eventgrid_subscription_list | List Event Grid subscriptions for topic <topic_name> in resource group <resource_group_name> | none |
| eventgrid_subscription_list | Show all Event Grid subscriptions in my subscription | none |
| eventgrid_subscription_list | List all Event Grid subscriptions in subscription \<subscription> | none |
| eventgrid_subscription_list | Show Event Grid subscriptions in resource group <resource_group_name> in subscription \<subscription> | none |
| eventgrid_subscription_list | List Event Grid subscriptions for subscription \<subscription> in location \<location> | context-required |

## Azure Event Hubs

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| eventhubs_eventhub_consumergroup_delete | Delete my consumer group <consumer_group_name> in my event hub <event_hub_name>, namespace <namespace_name>, and resource group <resource_group_name> | none |
| eventhubs_eventhub_consumergroup_get | List all consumer groups in my event hub <event_hub_name> in namespace <namespace_name> | none |
| eventhubs_eventhub_consumergroup_get | Get the details of my consumer group <consumer_group_name> in my event hub <event_hub_name>, namespace <namespace_name>, and resource group <resource_group_name> | none |
| eventhubs_eventhub_consumergroup_update | Create a new consumer group <consumer_group_name> in my event hub <event_hub_name>, namespace <namespace_name>, and resource group <resource_group_name> | none |
| eventhubs_eventhub_consumergroup_update | Update my consumer group <consumer_group_name> in my event hub <event_hub_name>, namespace <namespace_name>, and resource group <resource_group_name> | clarification-required |
| eventhubs_eventhub_delete | Delete my event hub <event_hub_name> in my namespace <namespace_name> and resource group <resource_group_name> | none |
| eventhubs_eventhub_get | List the Event Hub entities inside Event Hubs namespace <namespace_name>; do not return namespace details | none |
| eventhubs_eventhub_get | Get the details of my event hub <event_hub_name> in my namespace <namespace_name> and resource group <resource_group_name> | none |
| eventhubs_eventhub_update | Create a new event hub <event_hub_name> in my namespace <namespace_name> and resource group <resource_group_name> | none |
| eventhubs_eventhub_update | Update my event hub <event_hub_name> in my namespace <namespace_name> and resource group <resource_group_name> | clarification-required |
| eventhubs_namespace_delete | Delete Azure Event Hubs namespace <namespace_name> in resource group <resource_group_name> | none |
| eventhubs_namespace_get | List all Event Hubs namespaces in my subscription | none |
| eventhubs_namespace_get | Get the details of my namespace <namespace_name> in my resource group <resource_group_name> | investigation-required |
| eventhubs_namespace_update | Create a new Azure Event Hubs namespace <namespace_name> in resource group <resource_group_name> | none |
| eventhubs_namespace_update | Update my namespace <namespace_name> in my resource group <resource_group_name> | clarification-required |
| eventhubs_namespace_update | Create Standard Event Hubs namespace <namespace_name> in <resource_group_name> in <location> with SAS authentication disabled | none |
| eventhubs_namespace_update | Create Standard Event Hubs namespace <namespace_name> in <resource_group_name> in <location> and explicitly enable SAS authentication | none |

## Azure File Shares

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| fileshares_fileshare_create | Create a new file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_create | Create file share <file_share_name> in resource group <resource_group_name> with 100 GB storage | none |
| fileshares_fileshare_create | Create a file share named <file_share_name> in location \<location> with resource group <resource_group_name> | none |
| fileshares_fileshare_create | Set up a new file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_create | Create an NFS file share <file_share_name> in location \<location> in resource group <resource_group_name> with NFS encryption in transit enabled | none |
| fileshares_fileshare_create | Create NFS share \<file_share_name> in \<resource_group_name> in \<location> with root squashing and encrypted transit | none |
| fileshares_fileshare_create | Create NFS share \<file_share_name> in \<resource_group_name> in \<location>; explicitly enabled no root squashing and unencrypted transit for an isolated test | none |
| fileshares_fileshare_delete | Delete the file share <file_share_name> from resource group <resource_group_name> | none |
| fileshares_fileshare_delete | Remove file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_get | List all file shares in my subscription | none |
| fileshares_fileshare_get | Show me the file shares in resource group <resource_group_name> | none |
| fileshares_fileshare_get | Get details of file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_get | Show me the file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_get | What file shares exist in resource group <resource_group_name>? | none |
| fileshares_limits | Get the file share limits for subscription \<subscription> in location \<location> | investigation-required |
| fileshares_limits | Get the Azure Files share service limits in my subscription for location \<location> | none |
| fileshares_limits | Use Azure File Shares service limits to show provisioning constants for location \<location>; do not use Azure resource quota usage | none |
| fileshares_fileshare_check-name-availability | Check if file share name <file_share_name> is available in \<location> in subscription \<subscription> | none |
| fileshares_fileshare_check-name-availability | Is the file share name <file_share_name> available in \<location>? | none |
| fileshares_fileshare_check-name-availability | Verify availability of file share name <file_share_name> in \<location> | none |
| fileshares_rec | Get Azure Files provisioning recommendations for <provisioned_storage_in_gib> GiB in location \<location> in subscription \<subscription>| none |
| fileshares_rec | Show me provisioning recommendations for <provisioned_storage_in_gib> GiB of Azure File Shares storage in location \<location> | none |
| fileshares_rec | Get the recommended Azure File Shares provisioning settings for <provisioned_storage_in_gib> GiB in location \<location> | none |
| fileshares_fileshare_snapshot_create | Create a snapshot of file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_snapshot_create | Create a snapshot for file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_snapshot_create | Take a snapshot of file share <file_share_name> | none |
| fileshares_fileshare_snapshot_delete | Delete the snapshot <snapshot_id> from file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_snapshot_delete | Remove snapshot <snapshot_id> from file share <file_share_name> | none |
| fileshares_fileshare_snapshot_get | List all snapshots for file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_snapshot_get | Show me the snapshots of file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_snapshot_get | Get snapshot <snapshot_id> for file share <file_share_name> | clarification-required |
| fileshares_fileshare_snapshot_update | Update the snapshot <snapshot_id> of file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_snapshot_update | Update metadata for snapshot <snapshot_id> of file share <file_share_name> | clarification-required |
| fileshares_fileshare_peconnection_get | List all private endpoint connections for file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_peconnection_get | Show me the private endpoint connections for file share <file_share_name> | none |
| fileshares_fileshare_peconnection_get | Get private endpoint connection <connection_name> for file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_peconnection_get | What private endpoint connections exist for file share <file_share_name>? | none |
| fileshares_fileshare_peconnection_update | Approve the private endpoint connection <connection_name> for file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_peconnection_update | Reject private endpoint connection <connection_name> for file share <file_share_name> | clarification-required |
| fileshares_fileshare_peconnection_update | Update private endpoint connection <connection_name> status to Approved for file share <file_share_name> | none |
| fileshares_fileshare_peconnection_update | Change the status of private endpoint connection <connection_name> to Rejected | clarification-required |
| fileshares_fileshare_update | Update file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_update | Update the provisioned storage for file share <file_share_name> to 200 GB | none |
| fileshares_fileshare_update | Enable NFS encryption in transit for file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_update | Disable NFS encryption in transit on file share <file_share_name> in resource group <resource_group_name> | none |
| fileshares_fileshare_update | Modify file share <file_share_name> in resource group <resource_group_name> with new settings | clarification-required |
| fileshares_usage | Use Azure File Shares usage data for subscription \<subscription> in location \<location>; do not use Azure resource-provider quota usage | none |
| fileshares_usage | Show me Azure File Shares usage statistics in location \<location> | none |
| fileshares_usage | Use Azure File Shares usage statistics for subscription \<subscription> in location \<location>; do not use Azure resource-provider quota usage | none |

## Azure Function App

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| functionapp_get | Describe the function app <function_app_name> in resource group <resource_group_name> | none |
| functionapp_get | Get configuration for function app <function_app_name> | none |
| functionapp_get | Get function app status for <function_app_name> | none |
| functionapp_get | Get information about my function app <function_app_name> in <resource_group_name> | none |
| functionapp_get | Retrieve host name and status of function app <function_app_name> | none |
| functionapp_get | Show function app details for <function_app_name> in <resource_group_name> | none |
| functionapp_get | Show me the details for the function app <function_app_name> | none |
| functionapp_get | Show plan and region for function app <function_app_name> | none |
| functionapp_get | Show the VNet integration subnet and Flex Consumption settings for function app <function_app_name> in <resource_group_name> | none |
| functionapp_get | What is the status of function app <function_app_name>? | none |
| functionapp_get | List all function apps in my subscription | none |
| functionapp_get | Show me my Azure function apps | none |
| functionapp_get | What function apps do I have? | none |

## Azure Functions Templates

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| functions_language_list | Check the available languages that Azure Functions supports. | none |
| functions_language_list | Use Azure Functions language discovery to list the supported languages and compare them | none |
| functions_language_list | Use Azure Functions runtime discovery to list the available runtime versions | none |
| functions_project_get | Use Azure Functions project get to return the generated files for a new Python Functions project; do not install dependencies, build, or run the project | none |
| functions_project_get | Generate the project files for a TypeScript Azure Functions app | none |
| functions_project_get | Use an Azure Functions project template to create boilerplate for a Java app using JDK 21 | none |
| functions_project_get | Use Azure Functions project get to return the generated files for a new Go Functions project; do not install dependencies, build, or run the project | none |
| functions_template_get | Get the available triggers and bindings for C# Azure Functions. | none |
| functions_template_get | Show me all the Python Azure Function templates | none |
| functions_template_get | Create a Timer trigger function in C# that runs every 5 minutes | none |
| functions_template_get | Show me a Cosmos DB trigger with an output binding in Java | none |
| functions_template_get | Generate a MCP Tool trigger in TypeScript for Node.js 22 | none |
| functions_template_get | Show me all the Go Azure Function templates | none |

## Azure Insights

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| insights_get | Generate insights from my current subscription | none |
| insights_get | Use Azure Insights to analyze what is deployed across my Azure environment and highlight notable infrastructure patterns | none |
| insights_get | Analyze my tenant and give me insights about the overall infrastructure | none |
| insights_get | Use Azure Insights to analyze my existing Azure environment and summarize its deployed resources | none |
| insights_get | Analyze subscription <subscription_id> for architectural patterns | none |
| insights_get | Analyze my Azure infrastructure and surface patterns to help me plan my next project | none |
| insights_get | Generate insights about my Azure environment to help me plan a new data analytics platform | none |
| insights_get | What insights can you derive about my subscription to help me plan a containerized microservices workload on AKS? | none |

## Azure IoT Hub

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| iothub_device_list | List devices in IoT Hub <hub_name> in resource group <resource_group_name> | none |
| iothub_device_list | Show the registered devices in IoT Hub <hub_name> | none |
| iothub_device_list | List the registered devices for IoT Hub <hub_name> in subscription <subscription_id> | none |
| iothub_device_show | Show device <device_id> in IoT Hub <hub_name> in resource group <resource_group_name> | none |
| iothub_device_show | Get the device identity for <device_id> in IoT Hub <hub_name> | none |
| iothub_device_stats | Show device statistics for IoT Hub <hub_name> in resource group <resource_group_name> | none |
| iothub_device_stats | How many devices are registered in IoT Hub <hub_name>? | none |
| iothub_device_twin_get | Get the device twin for <device_id> in IoT Hub <hub_name> | none |
| iothub_device_twin_get | Show desired and reported properties for device <device_id> in IoT Hub <hub_name> | none |
| iothub_hub_get | Get details for IoT Hub <hub_name> in resource group <resource_group_name> | none |
| iothub_hub_get | Show IoT Hub <hub_name> in resource group <resource_group_name> for subscription <subscription_id> | none |
| iothub_hub_get | Retrieve IoT Hub <hub_name> metadata from resource group <resource_group_name> | none |
| iothub_query_run | Run the query "SELECT * FROM devices WHERE status = 'enabled'" against IoT Hub <hub_name> | none |
| iothub_query_run | Run an IoT Hub device query equivalent to "SELECT * FROM devices" against IoT Hub <hub_name> in resource group <resource_group_name>; do not use the device-list operation | none |
| iothub_query_run | Find devices in IoT Hub <hub_name> where reported batteryLevel is less than 20 | none |
| iothub_query_run | Find devices in IoT Hub <hub_name> where tag environment equals 'production' | none |
| iothub_routing_endpoint-diagnostics | Show routing endpoint diagnostics evidence for IoT Hub <hub_name> in resource group <resource_group_name> | none |
| iothub_routing_endpoint-diagnostics | Get routing endpoint diagnostics metrics for IoT Hub <hub_name> from <start_time> through <end_time> | none |
| iothub_routing_endpoint-diagnostics | Check whether routing endpoint <endpoint_name> on IoT Hub <hub_name> has a missing target, unavailable metrics, or observed delivery failures in the past six hours | none |
| iothub_routing_endpoint-diagnostics | Show which routing metrics returned no data for IoT Hub <hub_name> without assuming the hub is idle or healthy | none |
| iothub_routing_endpoint-health | Show routing endpoint health for IoT Hub <hub_name> in resource group <resource_group_name> | none |
| iothub_routing_endpoint-health | Get the current routing endpoint health for endpoint <endpoint_name> on IoT Hub <hub_name> | none |

## Azure IoT Operations

| Tool Name | Test Prompt |
|:----------|:----------|
| iotoperations_instance_get | Get details for Azure IoT Operations instance <instance_name> in resource group <resource_group_name> |
| iotoperations_instance_get | Show the Azure IoT Operations instance <instance_name> in resource group <resource_group_name> |
| iotoperations_instance_list | List all Azure IoT Operations instances in my subscription |
| iotoperations_instance_list | What Azure IoT Operations instances do I have in resource group <resource_group_name>? |

## Azure Key Vault

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| keyvault_admin_settings_get | Get the account settings for my key vault <key_vault_account_name> | none |
| keyvault_admin_settings_get | Show me the account settings for managed HSM keyvault <key_vault_account_name> | none |
| keyvault_admin_settings_get | Get the value of the <setting_name> administrative setting in Key Vault <key_vault_account_name> | none |
| keyvault_certificate_create | Create a new certificate called <certificate_name> in the key vault <key_vault_account_name> | none |
| keyvault_certificate_create | Generate a certificate named <certificate_name> in key vault <key_vault_account_name> | none |
| keyvault_certificate_create | Request creation of certificate <certificate_name> in the key vault <key_vault_account_name> | none |
| keyvault_certificate_create | Provision a new key vault certificate <certificate_name> in vault <key_vault_account_name> | none |
| keyvault_certificate_create | Issue a certificate <certificate_name> in key vault <key_vault_account_name> | none |
| keyvault_certificate_get | Show me the certificate <certificate_name> in the key vault <key_vault_account_name> | none |
| keyvault_certificate_get | Show me the details of the certificate <certificate_name> in the key vault <key_vault_account_name> | none |
| keyvault_certificate_get | Get the certificate <certificate_name> from vault <key_vault_account_name> | none |
| keyvault_certificate_get | Display the certificate details for <certificate_name> in vault <key_vault_account_name> | none |
| keyvault_certificate_get | Retrieve certificate metadata for <certificate_name> in vault <key_vault_account_name> | none |
| keyvault_certificate_import | Import the certificate in file <file_path> into the key vault <key_vault_account_name> | context-required |
| keyvault_certificate_import | Import a certificate into the key vault <key_vault_account_name> using the name <certificate_name> | clarification-required |
| keyvault_certificate_import | Upload certificate file <file_path> to key vault <key_vault_account_name> | context-required |
| keyvault_certificate_import | Load certificate <certificate_name> from file <file_path> into vault <key_vault_account_name> | context-required |
| keyvault_certificate_import | Add existing certificate file <file_path> to the key vault <key_vault_account_name> with name <certificate_name> | context-required |
| keyvault_certificate_get | List all certificates in the key vault <key_vault_account_name> | none |
| keyvault_certificate_get | Show me the certificates in the key vault <key_vault_account_name> | none |
| keyvault_certificate_get | What certificates are in the key vault <key_vault_account_name>? | none |
| keyvault_certificate_get | List certificate names in vault <key_vault_account_name> | none |
| keyvault_certificate_get | Enumerate certificates in key vault <key_vault_account_name> | none |
| keyvault_certificate_get | Show certificate names in the key vault <key_vault_account_name> | none |
| keyvault_key_create | Create a new key called <key_name> with the RSA type in the key vault <key_vault_account_name> | none |
| keyvault_key_create | Generate a key <key_name> with type <key_type> in vault <key_vault_account_name> | none |
| keyvault_key_create | Create an oct key in the vault <key_vault_account_name> | none |
| keyvault_key_create | Create an RSA key in the vault <key_vault_account_name> with name <key_name> | none |
| keyvault_key_create | Create an EC key with name <key_name> in the vault <key_vault_account_name> | none |
| keyvault_key_get | Show me the key <key_name> in the key vault <key_vault_account_name> | none |
| keyvault_key_get | Show me the details of the key <key_name> in the key vault <key_vault_account_name> | none |
| keyvault_key_get | Get the key <key_name> from vault <key_vault_account_name> | none |
| keyvault_key_get | Display the key details for <key_name> in vault <key_vault_account_name> | none |
| keyvault_key_get | Retrieve key metadata for <key_name> in vault <key_vault_account_name> | none |
| keyvault_key_get | List all keys in the key vault <key_vault_account_name> | none |
| keyvault_key_get | Show me the keys in the key vault <key_vault_account_name> | none |
| keyvault_key_get | What keys are in the key vault <key_vault_account_name>? | none |
| keyvault_key_get | List key names in vault <key_vault_account_name> | none |
| keyvault_key_get | Enumerate keys in key vault <key_vault_account_name> | none |
| keyvault_key_get | Show key names in the key vault <key_vault_account_name> | none |
| keyvault_secret_create | Create a new secret called <secret_name> with value <secret_value> in the key vault <key_vault_account_name> | none |
| keyvault_secret_create | Set a secret named <secret_name> with value <secret_value> in key vault <key_vault_account_name> | none |
| keyvault_secret_create | Store secret <secret_name> value <secret_value> in the key vault <key_vault_account_name> | none |
| keyvault_secret_create | Add a new version of secret <secret_name> with value <secret_value> in vault <key_vault_account_name> | none |
| keyvault_secret_create | Update secret <secret_name> to value <secret_value> in the key vault <key_vault_account_name> | none |
| keyvault_secret_get | Show me the secret <secret_name> in the key vault <key_vault_account_name> | none |
| keyvault_secret_get | Show me the details of the secret <secret_name> in the key vault <key_vault_account_name> | none |
| keyvault_secret_get | Get the secret <secret_name> from vault <key_vault_account_name> | none |
| keyvault_secret_get | Display the secret details for <secret_name> in vault <key_vault_account_name> | none |
| keyvault_secret_get | Retrieve secret metadata for <secret_name> in vault <key_vault_account_name> | none |
| keyvault_secret_get | List all secrets in the key vault <key_vault_account_name> | none |
| keyvault_secret_get | Get the collection of secret metadata from key vault <key_vault_account_name>; omit a secret name to enumerate the vault's secrets | none |
| keyvault_secret_get | What secrets are in the key vault <key_vault_account_name>? | none |
| keyvault_secret_get | Get all secret names and metadata from vault <key_vault_account_name> by enumerating secrets without a specific secret name | none |
| keyvault_secret_get | Enumerate secrets in key vault <key_vault_account_name> | none |
| keyvault_secret_get | Show secrets names in the key vault <key_vault_account_name> | none |

## Azure Kubernetes Service (AKS)

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| aks_cluster_get | Get the configuration of AKS cluster \<cluster-name> in resource group \<resource-group> | none |
| aks_cluster_get | Show me the details of AKS cluster \<cluster-name> in resource group \<resource-group> | none |
| aks_cluster_get | Show me the network configuration for AKS cluster \<cluster-name> in resource group \<resource-group> | none |
| aks_cluster_get | What are the details of my AKS cluster \<cluster-name> in \<resource-group>? | none |
| aks_cluster_get | List all AKS clusters in my subscription | none |
| aks_cluster_get | Show me my Azure Kubernetes Service clusters | none |
| aks_cluster_get | What AKS clusters do I have? | none |
| aks_nodepool_get | Get details for nodepool \<nodepool-name> in AKS cluster \<cluster-name> in \<resource-group> | none |
| aks_nodepool_get | Show me the configuration for nodepool \<nodepool-name> in AKS cluster \<cluster-name> in resource group \<resource-group> | none |
| aks_nodepool_get | What is the setup of nodepool \<nodepool-name> for AKS cluster \<cluster-name> in \<resource-group>? | none |
| aks_nodepool_get | List nodepools for AKS cluster \<cluster-name> in \<resource-group> | none |
| aks_nodepool_get | Show me the nodepool list for AKS cluster \<cluster-name> in \<resource-group> | none |
| aks_nodepool_get | What nodepools do I have for AKS cluster \<cluster-name> in \<resource-group> | none |

## Azure Load Testing

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| loadtesting_test_create | Create a basic URL test using the following endpoint URL \<test-url> that runs for 30 minutes with 45 virtual users. The test name is \<sample-name> with the test id \<test-id> and the load testing resource is \<load-test-resource> in the resource group \<resource-group> in my subscription | none |
| loadtesting_test_get | Get the load test with id \<test-id> in the load test resource \<test-resource> in resource group \<resource-group> | none |
| loadtesting_testresource_create | Create a load test resource \<load-test-resource-name> in the resource group \<resource-group> in my subscription | none |
| loadtesting_testresource_list | List all load testing resources in the resource group \<resource-group> in my subscription | none |
| loadtesting_testrun_get | Get the load test run with id \<testrun-id> in the load test resource \<test-resource> in resource group \<resource-group> | none |
| loadtesting_testrun_get | Get all the load test runs for the test with id \<test-id> in the load test resource \<test-resource> in resource group \<resource-group> | none |
| loadtesting_testrun_createorupdate | Create a test run using the id \<testrun-id> for test \<test-id> in the load testing resource \<load-testing-resource> in resource group \<resource-group>. Use the name of test run \<display-name> and description as \<description> | none |
| loadtesting_testrun_createorupdate | Update a test run display name as \<display-name> for the id \<testrun-id> for test \<test-id> in the load testing resource \<load-testing-resource> in resource group \<resource-group>. | none |

## Azure Managed Grafana

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| grafana_list | List all Azure Managed Grafana in one subscription | none |

## Azure Managed Lustre

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| managedlustre_fs_blob_autoexport_cancel | Cancel the autoexport job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_autoexport_create | Create an autoexport job for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_autoexport_delete | Delete the autoexport job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_autoexport_get | Get the details of autoexport job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_autoexport_get | Show the list of autoexport jobs for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_autoimport_cancel | Cancel the autoimport job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_autoimport_create | Create an autoimport job for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_autoimport_delete | Delete the autoimport job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_autoimport_get | Get the details of autoimport job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_autoimport_get | Get the details of all the autoimport jobs for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_import_cancel | Cancel the one-time import job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_import_create | Create a one-time import job for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_import_delete | Delete the one-time import job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_import_get | Get the details of import job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_blob_import_get | List all one-time import jobs for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_create | Create an Azure Managed Lustre filesystem with name <filesystem_name>, size <filesystem_size>, SKU <sku>, and subnet <subnet_id> for availability zone \<zone>in location \<location>. Maintenance should occur on <maintenance_window_day> at <maintenance_window_time> | none |
| managedlustre_fs_expansion_create | Create an expansion job to increase the storage capacity of the Azure Managed Lustre filesystem <filesystem_name> to <new_size_tib> TiB in resource group <resource_group_name> | none |
| managedlustre_fs_expansion_delete | Delete the expansion job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_expansion_get | Get the details of expansion job <job_name> for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_expansion_get | List all expansion jobs for the Azure Managed Lustre filesystem <filesystem_name> in resource group <resource_group_name> | none |
| managedlustre_fs_list | List the Azure Managed Lustre filesystems in my subscription <subscription_name> | none |
| managedlustre_fs_list | List the Azure Managed Lustre filesystems in my resource group <resource_group_name> | none |
| managedlustre_fs_sku_get | List the Azure Managed Lustre SKUs available in location \<location> | none |
| managedlustre_fs_subnetsize_ask | Tell me how many IP addresses I need for an Azure Managed Lustre filesystem of size <filesystem_size> using the SKU \<sku> | none |
| managedlustre_fs_subnetsize_validate | Validate if the network <subnet_id> can host Azure Managed Lustre filesystem of size <filesystem_size> using the SKU \<sku> | none |
| managedlustre_fs_update | Update the maintenance window of the Azure Managed Lustre filesystem <filesystem_name> to <maintenance_window_day> at <maintenance_window_time> | none |

## Azure Marketplace

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| marketplace_product_get | Get details about marketplace product <product_name> | none |
| marketplace_product_list | Search for Microsoft products in the marketplace | none |
| marketplace_product_list | Show me marketplace products from publisher <publisher_name> | none |
| marketplace_product_list | Get the next page of the previous Marketplace product listing using nextCursor unchanged as cursor and keep all original arguments, including sort and selected fields | context-required |

## Azure MCP Best Practices

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| get_azure_bestpractices_get | Get the latest Azure code generation best practices | none |
| get_azure_bestpractices_get | Get the latest Azure deployment best practices | none |
| get_azure_bestpractices_get | Get the latest Azure best practices | none |
| get_azure_bestpractices_get | Get the latest Azure Functions code generation best practices | none |
| get_azure_bestpractices_get | Get the latest Azure Functions deployment best practices | none |
| get_azure_bestpractices_get | Get the latest Azure Functions best practices | none |
| get_azure_bestpractices_get | Get the latest Azure Static Web Apps best practices | none |
| get_azure_bestpractices_get | What are azure function best practices? | none |
| get_azure_bestpractices_get | Use the Azure MCP best-practices guidance tool to get instructions for configuring Azure MCP in a coding-agent repository; do not create files or invoke cloud-agent customization | none |
| get_azure_bestpractices_ai_app | Get best practices for building AI applications in Azure | none |
| get_azure_bestpractices_ai_app | Show me the best practices for Microsoft Foundry agents code generation | none |
| get_azure_bestpractices_ai_app | Get guidance for building agents with Microsoft Foundry | none |
| get_azure_bestpractices_ai_app | Use the Azure MCP AI application best-practices tool to return guidance for building an app that manages travel queries; do not create files, install packages, or build the app | none |
| get_azure_bestpractices_ai_app | Use the Azure MCP AI application best-practices tool to return Microsoft Foundry guidance for an app that manages travel queries; do not create files, install packages, or build the app | none |

## Azure Migrate

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| azuremigrate_platformlandingzone_getguidance | Get guidance for enabling DDoS protection in my Landing Zone | none |
| azuremigrate_platformlandingzone_getguidance | How do I turn off Bastion in my Platform Landing Zone? | none |
| azuremigrate_platformlandingzone_getguidance | Show me how to change IP address ranges in my Platform Landing Zone | none |
| azuremigrate_platformlandingzone_getguidance | Get guidance for implementing zero trust in my Platform Landing Zone | none |
| azuremigrate_platformlandingzone_getguidance | How can I disable a policy in my Platform Landing Zone? | none |
| azuremigrate_platformlandingzone_getguidance | Get guidance for changing resource naming patterns in my Landing Zone | none |
| azuremigrate_platformlandingzone_getguidance | Show me how to modify network topology in my Landing Zone | none |
| azuremigrate_platformlandingzone_getguidance | Get guidance for updating management groups in my Platform Landing Zone | none |
| azuremigrate_platformlandingzone_getguidance | Get Azure Migrate Platform Landing Zone guidance for configuring DDoS protection in an existing landing zone | none |
| azuremigrate_platformlandingzone_getguidance | List all available policies by archetype in my Landing Zone | none |
| azuremigrate_platformlandingzone_getguidance | Use Azure Migrate Platform Landing Zone guidance to find policy assignments related to storage encryption in the landing-zone policy catalog | none |
| azuremigrate_platformlandingzone_request | Check if a platform landing zone already exists for migrate project \<migrate-project-name> in resource group \<resource-group-name> | none |
| azuremigrate_platformlandingzone_request | Update the landing zone parameters for migrate project \<migrate-project-name> in resource group \<resource-group-name> | none |
| azuremigrate_platformlandingzone_request | Set up a single region landing zone with Azure Firewall for migrate project \<migrate-project-name> | none |
| azuremigrate_platformlandingzone_request | Configure a multi-region landing zone with hub-spoke architecture for migrate project \<migrate-project-name> in resource group \<resource-group-name> | none |
| azuremigrate_platformlandingzone_request | Generate a platform landing zone for migrate project \<migrate-project-name> in resource group \<resource-group-name> | none |
| azuremigrate_platformlandingzone_request | Generate a platform landing zone | none |
| azuremigrate_platformlandingzone_request | Generate a platform landing zone and create a new migrate project with name \<migrate-project-name> in resource group \<resource-group-name> | none |
| azuremigrate_platformlandingzone_request | Start landing zone generation for migrate project \<migrate-project-name> | none |
| azuremigrate_platformlandingzone_request | Download the generated landing zone for migrate project \<migrate-project-name> in resource group \<resource-group-name> | none |
| azuremigrate_platformlandingzone_request | Check parameter status for migrate project \<migrate-project-name> in resource group \<resource-group-name> | none |
| azuremigrate_platformlandingzone_request | Verify if all parameters are set for migrate project \<migrate-project-name> | none |

## Azure Monitor

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| monitor_activitylog_list | List the activity logs of the last month for <resource_name> | none |
| monitor_healthmodels_get | Show me the health model <health_model_name> in resource group <resource_group> | none |
| monitor_healthmodels_inspect | Get the signal history of entity <entity_name> in health model <health_model_name> for the last day | none |
| monitor_healthmodels_inspect | List the entities of health model <health_model_name> and their health history | none |
| monitor_healthmodels_inspect | Show the dependencies of health model <health_model_name>: which entities roll up into which | none |
| monitor_healthmodels_inspect | Show what depends on entity <entity_name> in health model <health_model_name> | none |
| monitor_healthmodels_inspect | What are the degraded and unhealthy thresholds of the signals on entity <entity_name> in health model <health_model_name>? | none |
| monitor_healthmodels_inspect | Which entities of health model <health_model_name> are not healthy? | none |
| monitor_healthmodels_inspect | Why is health model <health_model_name> degraded? Trace it down to the signals that drive it | none |
| monitor_healthmodels_inspect | Why was health model <health_model_name> degraded at <time>? Trace it down to the signals that drove it then | none |
| monitor_healthmodels_list | List the Azure Monitor health models in my subscription | none |
| monitor_healthmodels_list | What health models are in resource group <resource_group>? | none |
| monitor_instrumentation_get-learning-resource | Get the onboarding learning resource at path <resource_path> | investigation-required |
| monitor_instrumentation_get-learning-resource | Use Azure Monitor instrumentation onboarding to get the learning-resource content at path <resource_path> | none |
| monitor_instrumentation_get-learning-resource | Use Azure Monitor instrumentation onboarding to get the learning resource file at path <resource_path> | none |
| monitor_instrumentation_get-learning-resource | List all available Azure Monitor onboarding learning resources | none |
| monitor_instrumentation_get-learning-resource | Show me all learning resource paths for Azure Monitor instrumentation | none |
| monitor_instrumentation_get-learning-resource | What learning resources are available for Azure Monitor instrumentation onboarding? | none |
| monitor_instrumentation_orchestrator-next | After completing the previous Azure Monitor instrumentation step, get the next action for session <session_id> with completion note <completion_note> | none |
| monitor_instrumentation_orchestrator-next | Get the next Azure Monitor instrumentation onboarding action for session <session_id> after I completed <completion_note> | none |
| monitor_instrumentation_orchestrator-next | Continue Azure Monitor instrumentation onboarding by returning the next orchestrator action for session <session_id> after completion note <completion_note> | none |
| monitor_instrumentation_orchestrator-start | Start Azure Monitor instrumentation orchestration for workspace <workspace_path> | none |
| monitor_instrumentation_orchestrator-start | Analyze workspace <workspace_path> and return the first Azure Monitor instrumentation step | none |
| monitor_instrumentation_orchestrator-start | Begin guided Azure Monitor onboarding for project at <workspace_path> and give me step one | investigation-required |
| monitor_instrumentation_send-brownfield-analysis | Send brownfield code analysis findings JSON <findings_json> to Azure Monitor instrumentation session <session_id> after analysis was requested | investigation-required |
| monitor_instrumentation_send-brownfield-analysis | Submit brownfield analysis findings <findings_json> to Azure Monitor instrumentation session <session_id> | none |
| monitor_instrumentation_send-brownfield-analysis | Send completed brownfield telemetry analysis <findings_json> to Azure Monitor instrumentation onboarding session <session_id> | none |
| monitor_instrumentation_send-enhancement-select | Submit enhancement selection keys <enhancement_keys> for Azure Monitor instrumentation session <session_id> after enhancement options are presented | investigation-required |
| monitor_instrumentation_send-enhancement-select | Continue instrumentation enhancement flow by sending selected keys <enhancement_keys> to session <session_id> | none |
| monitor_instrumentation_send-enhancement-select | Send chosen enhancement option keys <enhancement_keys> to Azure Monitor instrumentation onboarding session <session_id> | none |
| monitor_ingestion_upload | Upload these log records to Azure Monitor using data collection endpoint <ingestion_endpoint>, data collection rule <dcr_immutable_id> and stream <stream_name>: <log_data_json> | none |
| monitor_ingestion_upload | Send custom log data <log_data_json> to the Log Analytics table behind stream <stream_name> using data collection rule <dcr_immutable_id> | none |
| monitor_ingestion_validate | Validate this log data against the schema of data collection rule <dcr_name> in resource group <resource_group> before uploading: <log_data_json> | none |
| monitor_ingestion_validate | Check whether <log_data_json> is compliant with stream <stream_name> of data collection rule <dcr_name> in resource group <resource_group> | none |
| monitor_metrics_batchquery | Get the <metric_name> metric for storage accounts <resource_name_1>, <resource_name_2>, and <resource_name_3> over the last <time_period> | none |
| monitor_metrics_batchquery | Use one Azure Monitor batch metrics query to compare <metric_name> across resources <resource_name_1> and <resource_name_2> in resource group <resource_group> for the last <time_period>; do not issue a single-resource metrics query | none |
| monitor_metrics_batchquery | Query <aggregation_type> <metric_name> for multiple <resource_type> resources <resource_name_1>, <resource_name_2> in one request | none |
| monitor_metrics_definitions | Get metric definitions for <resource_type> <resource_name> from the namespace \<namespace> | none |
| monitor_metrics_definitions | Show me all available metrics and their definitions for storage account <account_name> | none |
| monitor_metrics_definitions | What metric definitions are available for the Application Insights resource <resource_name> | none |
| monitor_metrics_query | Query Azure Monitor metric time-series data to analyze performance trends and response-time metrics for Application Insights resource <resource_name> over the last <time_period>; do not query logs or metric definitions | none |
| monitor_metrics_query | Check the availability metrics for my Application Insights resource <resource_name> for the last <time_period> | none |
| monitor_metrics_query | Get the <aggregation_type> <metric_name> metric for <resource_type> <resource_name> over the last <time_period> with intervals | none |
| monitor_metrics_query | Investigate error rates and failed requests for Application Insights resource <resource_name> for the last <time_period> | investigation-required |
| monitor_metrics_query | Query the <metric_name> metric for <resource_type> <resource_name> for the last <time_period> | none |
| monitor_metrics_query | What's the request per second rate for my Application Insights resource <resource_name> over the last <time_period> | none |
| monitor_resource_log_query | Show me the logs for the past hour for the resource <resource_name> in the Log Analytics workspace <workspace_name> | none |
| monitor_table_list | List all tables in the Log Analytics workspace <workspace_name> | none |
| monitor_table_list | Show me the tables in the Log Analytics workspace <workspace_name> | none |
| monitor_table_type_list | List all available table types in the Log Analytics workspace <workspace_name> | none |
| monitor_table_type_list | Show me the available table types in the Log Analytics workspace <workspace_name> | none |
| monitor_traces_account_list | List the distributed trace accounts in my subscription | none |
| monitor_traces_account_list | Show me the Azure Monitor Workspaces enabled for Trace Store | none |
| monitor_traces_account_list | Which trace stores do I have in resource group <resource_group>? | investigation-required |
| monitor_traces_field_list | Show me the trace and span schema fields for Azure Monitor Workspace <workspace_name> in resource group <resource_group> | none |
| monitor_traces_field_list | What span attributes are available in distributed trace workspace <workspace_name> in resource group <resource_group>? | none |
| monitor_traces_query_analyze-critical-path | Analyze the critical path for trace IDs <trace_ids> in Trace Store workspace <workspace_name> in resource group <resource_group> from <start_time> to <end_time> | none |
| monitor_traces_query_analyze-critical-path | Which services dominate end-to-end latency on the critical path of trace IDs <trace_ids> in Azure Monitor Workspace Trace Store <workspace_name> in resource group <resource_group> from <start_time> to <end_time>? | none |
| monitor_traces_query_analyze-critical-path | Show p50, p95, and p99 critical-path latency grouped by service and operation for trace IDs <trace_ids> in Trace Store workspace <workspace_name> in resource group <resource_group> from <start_time> to <end_time> | none |
| monitor_traces_query_analyze-top-attributes | Find top attributes distinguishing traces where duration_nano > <threshold> during <selection_start_time> to <selection_end_time> from the pool of traces in Trace Store workspace <workspace_name> in resource group <resource_group> from <overall_start_time> to <overall_end_time> | none |
| monitor_traces_query_analyze-top-attributes | What attributes distinguish traces where error_rate > <threshold> during <selection_start_time> to <selection_end_time> from the baseline in Trace Store workspace <workspace_name> in resource group <resource_group> over <overall_start_time> to <overall_end_time>? | none |
| monitor_traces_query_analyze-top-attributes | Which attributes distinguish traces with more than <span_count> spans during <selection_start_time> to <selection_end_time> from the overall pool in Trace Store workspace <workspace_name> in resource group <resource_group> during <overall_start_time> to <overall_end_time>? Compare up to 10000 traces | none |
| monitor_traces_query_cancel | Cancel the running distributed trace query with operation id <operation_id> for workspace <workspace_name> in resource group <resource_group> | none |
| monitor_traces_query_compare-attributes | Compare attribute distributions for query <current_query> from <start_time> to <end_time> against <comparison_query> from <comparison_start_time> to <comparison_end_time> in workspace <workspace_name>, resource group <resource_group>, subscription <subscription_id> | none |
| monitor_traces_query_compare-attributes | What attributes differ between query <current_query> and <comparison_query> from <start_time> to <end_time> in workspace <workspace_name>, resource group <resource_group>, subscription <subscription_id>? | none |
| monitor_traces_query_compare-critical-path | Compare critical-path latency for trace IDs <current_trace_ids> against <comparison_trace_ids> from <start_time> to <end_time> in workspace <workspace_name>, resource group <resource_group>, subscription <subscription_id> | none |
| monitor_traces_query_compare-statistics | Compare latency percentiles by service for query <aggregation_query> from <start_time> to <end_time> against <comparison_start_time> to <comparison_end_time> in workspace <workspace_name>, resource group <resource_group>, subscription <subscription_id> | none |
| monitor_traces_query_compare-statistics | Compare statistics for query <current_aggregation_query> and <comparison_aggregation_query> from <start_time> to <end_time> in workspace <workspace_name>, resource group <resource_group>, subscription <subscription_id> | none |
| monitor_traces_query_resume | Resume polling the trace query with operation id <operation_id> for workspace <workspace_name> in resource group <resource_group> | none |
| monitor_traces_query_resume | Continue waiting for the existing distributed trace query operation <operation_id> in workspace <workspace_name> in resource group <resource_group> without submitting a new query | none |
| monitor_traces_query_resume | Fetch the results of the running distributed trace query operation <operation_id> for workspace <workspace_name> in resource group <resource_group> | none |
| monitor_traces_query_run | Find distributed traces with errors in the last <time_period> for workspace <workspace_name> in resource group <resource_group> | investigation-required |
| monitor_traces_query_run | Get the top slowest distributed traces for <service_name> in the last <time_period> for workspace <workspace_name> in resource group <resource_group> | none |
| monitor_traces_query_run | Query the last <time_period> of distributed traces in workspace <workspace_name> in resource group <resource_group> where duration exceeds <duration> | none |
| monitor_traces_query_run | Show me traces from service <service_name> over the last <time_period> for workspace <workspace_name> in resource group <resource_group> | none |
| monitor_webtests_createorupdate | Create a new Standard Web Test with name <webtest_resource_name> in my subscription in resource group <resource_group> in a given <appinsights_component> | none |
| monitor_webtests_createorupdate | Update an existing Standard Web Test with name <webtest_resource_name> in my subscription in resource group <resource_group> in a given <appinsights_component> | none |
| monitor_webtests_get | Get details for the web test named <webtest_resource_name> in resource group <resource_group> | none |
| monitor_webtests_get | List all web tests in my subscription | none |
| monitor_workspace_list | List all Log Analytics workspaces in my subscription | none |
| monitor_workspace_list | Show me my Log Analytics workspaces | none |
| monitor_workspace_list | Show me the Log Analytics workspaces in my subscription | none |
| monitor_workspace_log_query | Show me the logs for the past hour in the Log Analytics workspace <workspace_name> | none |
| monitor_workspace_log_search | Find records matching <search_query> in the Basic table <table_name> in Log Analytics workspace <workspace_name> in resource group <resource_group> over \<timespan> | none |
| monitor_workspace_log_search | Search the Auxiliary table <table_name> in workspace <workspace_name> in resource group <resource_group> for <search_query> during <timespan>, limited to \<limit> results | none |
| monitor_workspace_log_search | Search for <search_query> in the Basic or Auxiliary table <table_name> in Log Analytics workspace <workspace_name> in resource group <resource_group> over the last day | none |

## Azure Native ISV

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| datadog_monitoredresources_list | List all monitored resources in the Datadog resource <resource_name> | none |
| datadog_monitoredresources_list | Show me the monitored resources in the Datadog resource <resource_name> | none |

## Azure Quick Review CLI

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| extension_azqr | Check my Azure subscription for any compliance issues or recommendations | none |
| extension_azqr | Provide compliance recommendations for my current Azure subscription | none |
| extension_azqr | Scan my Azure subscription for compliance recommendations | none |

## Azure Quota

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| quota_region_availability_list | Show me the available regions for these resource types <resource_types> | none |
| quota_usage_check | Check usage information for <resource_type> in region \<region> | context-required |

## Azure RBAC

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| role_assignment_list | List all available role assignments in my subscription | none |
| role_assignment_list | Show me the available role assignments in my subscription | none |
| role_assignment_list | List the role assignments at scope /providers/Microsoft.Management/managementGroups/<management-group> | none |
| role_assignment_list | List the role assignments at scope /subscriptions/<subscription>/resourceGroups/<resource-group> | none |

## Azure Redis

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| redis_create | Create a new Redis resource named <resource_name> with SKU <sku_name> in resource group <resource_group_name> | none |
| redis_create | Create a new Redis resource for me | clarification-required |
| redis_create | Create a Redis cache named <resource_name> with SKU <sku_name> in resource group <resource_group_name> | none |
| redis_create | Create a new Redis cluster with name <resource_name>, SKU <sku_name> | clarification-required |
| redis_list | List all Redis resources in my subscription | none |
| redis_list | Show me my Redis resources | none |
| redis_list | Show me the Redis resources in my subscription | none |
| redis_list | Show me my Redis caches | none |
| redis_list | Get Redis clusters | none |

## Azure Resilience Management

| Tool Name | Test Prompt | Interaction |
|:----------|:----------|:----------|
| resiliency_drill_create | Create a zonal resilience drill named <drill_name> in service group <service_group> using subscription <subscription>, region <region>, resource group <resource_group>, and automated built-in roles | none |
| resiliency_drill_create | Create a regional resilience drill named <drill_name> in service group <service_group> using subscription <subscription>, region <region>, and manual RBAC setup | none |
| resiliency_drill_create | Create a resilience drill for service group <service_group> | clarification-required |
| resiliency_drill_create | Create a zonal resilience drill in service group <service_group> with Health Model monitoring for <health_model_id> using a system-assigned identity | clarification-required |
| resiliency_drill_create | Configure a new resilience drill with goal-assignment identity and Availability and Latency SLI monitoring | clarification-required |
| resiliency_drill_create | Create a zonal resilience drill named <drill_name> in service group <service_group> using subscription <subscription>, region <region>, automated built-in roles, and user-assigned identity <user_assigned_identity_id> for its monitoring | none |
| resiliency_drill_create | Create a zonal resilience drill named <drill_name> in service group <service_group> using subscription <subscription>, region <region>, automated built-in roles, and a drill-level managed identity of type user-assigned with identity <user_assigned_identity_id> | none |
| resiliency_drill_delete | Delete resilience drill <drill_name> from service group <service_group> | none |
| resiliency_drill_delete | Permanently remove drill <drill_name> in service group <service_group> | none |
| resiliency_drill_end | End resilience drill <drill_name> in service group <service_group> with a Success attestation and notes "Validation completed" | none |
| resiliency_drill_end | Stop the running resilience drill <drill_name> in service group <service_group> and attest it as Failed with notes "Validation failed" | none |
| resiliency_drill_get | List all resilience drills in service group <service_group> | none |
| resiliency_drill_get | Get the details of resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_update | Update resilience drill <drill_name> in service group <service_group> to use manual RBAC setup | none |
| resiliency_drill_update | Switch resilience drill <drill_name> in service group <service_group> to the AutomatedCustomRole RBAC setup mode | none |
| resiliency_drill_update | Change the Health Model monitored by resilience drill <drill_name> in service group <service_group> to <health_model_id> without changing its identity | none |
| resiliency_drill_update | Clear SLI monitoring on resilience drill <drill_name> in service group <service_group> while preserving its other configuration | none |
| resiliency_drill_update | Move the supporting resources of resilience drill <drill_name> in service group <service_group> to subscription \<subscription> and region \<region> | none |
| resiliency_drill_update | Change the Chaos resource identity of resilience drill <drill_name> in service group <service_group> to user-assigned identity <user_assigned_identity_id> | none |
| resiliency_drill_update | Change the managed identity of resilience drill <drill_name> in service group <service_group> to system-assigned plus user-assigned identity <user_assigned_identity_id> | none |
| resiliency_drill_update | Change the monitoring identity of resilience drill <drill_name> in service group <service_group> to user-assigned identity <user_assigned_identity_id> | none |
| resiliency_drill_update | Move the supporting resources of resilience drill <drill_name> in service group <service_group> to subscription <subscription> and region <region>, keeping its existing resource group <resource_group> | none |
| resiliency_drill_resource_get | List all drill resources for resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_resource_get | List all drill targets for resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_resource_get | Show the resources targeted by resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_resource_get | Get the complete details of drill resource <resource_name> for resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_resource_get | Get drill target <resource_name> for resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_resource_get | Retrieve the ARM properties of drill resource <resource_name> for resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_check-resync-readiness | Check whether resilience drill <drill_name> in service group <service_group> is ready to resync | none |
| resiliency_drill_check-resync-readiness | Run a resync readiness check for resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_validate-for-execution | Validate resilience drill <drill_name> in service group <service_group> for execution from source location <source_location> | none |
| resiliency_drill_validate-for-execution | Preflight resilience drill <drill_name> in service group <service_group> to confirm it is ready to run from source locations <source_locations> | none |
| resiliency_drill_validate-for-execution | Validate resilience drill <drill_name> in service group <service_group> for Reprotect without specifying source locations | investigation-required |
| resiliency_drill_validate-for-execution | Preflight resilience drill <drill_name> in service group <service_group> using default validation from source location <source_location> | none |
| resiliency_drill_resource_add-or-update | Add resource <resource_id> to resilience drill <drill_name> in service group <service_group> with a fault duration of <fault_duration_minutes> minutes | none |
| resiliency_drill_resource_add-or-update | Update or exclude the resources of resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_start | Start resilience drill <drill_name> in service group <service_group> in Failover mode | none |
| resiliency_drill_start | Run resilience drill <drill_name> in service group <service_group> as a TestFailover | none |
| resiliency_drill_run_get | List all runs of drill <drill_name> in service group <service_group> | none |
| resiliency_drill_run_get | Get drill run <drill_run_name> for drill <drill_name> in service group <service_group> | none |
| resiliency_drill_run_add-notes | Add the note \<notes> to drill run <drill_run_name> for drill <drill_name> in service group <service_group> | none |
| resiliency_drill_run_failover | Start failover for drill run <drill_run_name> of drill <drill_name> in service group <service_group>, using source location <source_location> | none |
| resiliency_drill_run_failover | Start failover for drill run <drill_run_name> of resilience drill <drill_name> in service group <service_group> from physical zone <source_location> and continue automatically to failover after fault injection | none |
| resiliency_drill_run_failover | Fail over drill run <drill_run_name> from physical zone <source_location> and pause for manual input instead of automatic failover | none |
| resiliency_drill_run_failover | Fail over selected drill-resource ARM IDs <drill_resource_ids> in drill run <drill_run_name> of drill <drill_name> in service group <service_group> from physical zones <source_locations>, and automatically continue after fault injection | none |
| resiliency_drill_run_failover | Fail over drill run <drill_run_name> of drill <drill_name> in service group <service_group> from <source_location> with user consent allowed even though the recovery plan is not Ready | none |
| resiliency_drill_run_resume | Resume paused drill run <drill_run_name> for drill <drill_name> in service group <service_group> and proceed from fault injection to failover | none |
| resiliency_drill_run_mark-complete | Mark the FaultInjection stage of drill run <drill_run_name> for drill <drill_name> in service group <service_group> as complete | none |
| resiliency_drill_run_mark-complete | Complete the fault injection stage of drill run <drill_run_name> for drill <drill_name> in service group <service_group> so the drill run can proceed | investigation-required |
| resiliency_drill_run_reprotect | Reprotect failed-over resources in drill run <drill_run_name> for drill <drill_name> in service group <service_group> | none |
| resiliency_drill_run_reprotect | Reprotect only recovery resources <resource_ids> in drill run <drill_run_name> of resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_run_reprotect | Start reprotection for all qualified resources in drill run <drill_run_name> without specifying a resource selection | none |
| resiliency_drill_run_generate-report | Generate the report for drill run <drill_run_name> of resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_run_generate-report | Regenerate the resilience drill run report for run <drill_run_name> of drill <drill_name> in service group <service_group> and show its generation status | none |
| resiliency_drill_run_get-report-download-url | Get the download URL for the generated report of drill run <drill_run_name> of resilience drill <drill_name> in service group <service_group> | none |
| resiliency_drill_run_get-report-download-url | Give me a link to download the HTML report for resilience drill run <drill_run_name> of drill <drill_name> in service group <service_group> | none |
| resiliency_drill_run_resource_get | List all resources of drill run <drill_run_name> for drill <drill_name> in service group <service_group> | none |
| resiliency_drill_run_resource_get | Get resource <resource_name> from drill run <drill_run_name> for drill <drill_name> in service group <service_group> | none |
| resiliency_goal_assignment_get | List all resilience goal assignments in service group <service_group> | none |
| resiliency_goal_assignment_get | Get goal assignment <goal_assignment_name> in service group <service_group>, including its zonal resiliency requirement, service-level indicator targets, and provisioning state | none |
| resiliency_goal_assignment_create | Create resilience goal assignment <goal_assignment_name> in service group <service_group> with zonal resiliency required and no service-level targets | none |
| resiliency_goal_assignment_create | Create a new resilience goal assignment <goal_assignment_name> in service group <service_group> with zonal resiliency required and existing Microsoft.Monitor/slis resource <existing_sli_arm_id> in that same service group; I have read access to it | none |
| resiliency_goal_assignment_update | Clear all service-level indicator associations of existing goal assignment <goal_assignment_name> in service group <service_group>, preserving its zonal requirement and not deleting the indicators | none |
| resiliency_goal_assignment_update | Replace only the service-level indicator associations of goal assignment <goal_assignment_name> in service group <service_group> with existing Microsoft.Monitor/slis resource <existing_sli_arm_id> in that same service group, retaining its zonal requirement; I have read access to the indicator | none |
| resiliency_goal_assignment_delete | Delete goal assignment <goal_assignment_name> from service group <service_group>, leaving its underlying Azure resources intact | none |
| resiliency_goal_assignment_delete | Remove resilience goal assignment <goal_assignment_name> in service group <service_group> and report whether it existed or was already absent | none |
| resiliency_goal_assignment_recommend-capacity | Recommend zonal resiliency capacity for resource <resource_arm_id> in goal assignment <goal_assignment_name> in service group <service_group>, without provisioning capacity | none |
| resiliency_goal_assignment_recommend-capacity | Start a capacity assessment for automatically discovered non-resilient resources in goal assignment <goal_assignment_name> in service group <service_group> and return the operation ID | none |
| resiliency_goal_assignment_refresh-resources | Refresh the tracked resources of goal assignment <goal_assignment_name> in service group <service_group> after new members were added to the service group | none |
| resiliency_goal_assignment_refresh-resources | Rediscover resources for resilience goal assignment <goal_assignment_name> in service group <service_group> after membership removals, without changing manual attestations | none |
| resiliency_goal_assignment_update-resources | Exclude resource <resource_arm_id> from zonal goal participation in assignment <goal_assignment_name> in service group <service_group> without deleting the resource | none |
| resiliency_goal_assignment_update-resources | Record ManuallyAttested zonal resiliency for resource <resource_arm_id> in goal assignment <goal_assignment_name> in service group <service_group>; I have verified its resilience | none |
| resiliency_goal_assignment_update-resources | In resilience goal assignment <goal_assignment_name> in service group <service_group>, confirm that I approve the ZonePinnedVmWithZrsDisk zonal resilience solution for goal resource <resource_arm_id> | none |
| resiliency_goal_resource_get | List all resources (members) of goal assignment <goal_assignment_name> in service group <service_group> | investigation-required |
| resiliency_goal_resource_get | Get goal resource <resource_name> for assignment <goal_assignment_name> in service group <service_group> and show its resourceArmId and nested zonalResiliency participation, attestation, and user confirmation | none |
| resiliency_recoveryjob_get | List all recovery jobs of recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_recoveryjob_get | Get the details of recovery job <recovery_job_name> for recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_recoveryjob_resource_get | List all resources (targets) of recovery job <recovery_job_name> for recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_recoveryjob_resource_get | Get the recovery job resource <resource_name> for recovery job <recovery_job_name> of recoveryplan <recoveryplan_name> in service group <service_group> | investigation-required |
| resiliency_recoveryjob_resume | Resume paused recovery job <recovery_job_name> for recoveryplan <recoveryplan_name> in service group <service_group> with description \<description> | none |
| resiliency_recoveryjob_resume | Use Azure Resiliency Management to resume, not retry, paused recovery job <recovery_job_name> for recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_recoveryjob_retry | Use Azure Resiliency Management recovery-job retry to retry failed recovery job <recovery_job_name> for recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_recoveryjob_retry | Use Azure Resiliency Management recovery-job retry to rerun failed recovery job <recovery_job_name> for recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_recoveryplan_create | Create a Zonal recoveryplan named <recoveryplan_name> in service group <service_group> | clarification-required |
| resiliency_recoveryplan_create | Set up a Zonal recoveryplan named <recoveryplan_name> in service group <service_group>. Use a system-assigned managed identity, description <plan_description>, and default recovery group description <default_group_description> | none |
| resiliency_recoveryplan_create | Create Zonal recoveryplan <recoveryplan_name> in service group <service_group> and attach user-assigned managed identity <user_assigned_identity_resource_id>. Use <plan_description> for the plan description and <default_group_description> for the default recovery group | none |
| resiliency_recoveryplan_create | Use Azure Resiliency Management recovery-plan create or update to set recoveryplan <recoveryplan_name> in service group <service_group> to a system-assigned managed identity and description <plan_description>; retain its stored Zonal plan type and recovery groups | none |
| resiliency_recoveryplan_create | Create Zonal recoveryplan <recoveryplan_name> in service group <service_group> with a system-assigned managed identity, plan description <plan_description>, default recovery group description <default_group_description>, and one additional recovery group described as <additional_group_description> | none |
| resiliency_recoveryplan_create | Create Zonal recoveryplan <recoveryplan_name> in service group <service_group> with a system-assigned managed identity and plan description <plan_description>. Add manual pre-action <manual_action_name> with timeout <timeout_minutes> to the default group, and add CustomRunbook post-action <runbook_action_name> with timeout <runbook_timeout_minutes> using Automation runbook <runbook_resource_id> to an additional group described as <additional_group_description> | none |
| resiliency_recoveryplan_create | Create Zonal recoveryplan <recoveryplan_name> in service group <service_group> with a system-assigned managed identity, plan description <plan_description>, and default group description <default_group_description>. Add a ManualAction pre-action named <manual_action_name>, description <manual_action_description>, and timeout <timeout_minutes> to the default group | none |
| resiliency_recoveryplan_create | Update the identity of zonal resilience recoveryplan <recoveryplan_name> in service group <service_group> from system-assigned to a user-assigned managed identity | clarification-required |
| resiliency_recoveryplan_create | Update recoveryplan <recoveryplan_name> in service group <service_group> to use both its system-assigned identity and user-assigned managed identity <user_assigned_identity_resource_id>. Preserve its existing plan settings | none |
| resiliency_recoveryplan_create | Create Zonal recoveryplan <recoveryplan_name> in service group <service_group> with no managed identity and description <plan_description> | none |
| resiliency_recoveryplan_create | Create Zonal recoveryplan <recoveryplan_name> in service group <service_group> with a system-assigned managed identity, plan description <plan_description>, and default recovery group unique ID <default_group_unique_id> | none |
| resiliency_recoveryplan_create | Create Zonal recoveryplan <recoveryplan_name> in service group <service_group> with user-assigned managed identity <user_assigned_identity_resource_id> and plan description <plan_description>. Add CustomRunbook pre-action <runbook_action_name> with timeout <runbook_timeout_minutes> using Automation runbook <runbook_resource_id> that runs as associated user-assigned identity <runbook_identity_resource_id> | none |
| resiliency_recoveryplan_checkreadiness | Check whether recoveryplan <recoveryplan_name> and its protected resources are ready for recovery operations in service group <service_group> | none |
| resiliency_recoveryplan_checkreadiness | Discover readiness issues for the resources in recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_recoveryplan_delete | Delete the entire recoveryplan <recoveryplan_name> from service group <service_group> | none |
| resiliency_recoveryplan_delete | Recoveryplan <recoveryplan_name> is no longer needed. Delete it from resilience service group <service_group> | none |
| resiliency_recoveryplan_failover | Start Azure Resiliency Management recovery-plan failover for qualified resources in recoveryplan <recoveryplan_name> from source location <source_location> in service group <service_group>; I authorize this failover | none |
| resiliency_recoveryplan_failover | Fail over recoveryplan <recoveryplan_name> in service group <service_group> without specifying source locations or recovery resources | clarification-required |
| resiliency_recoveryplan_finalize | Complete or finalize the current recoveryplan operation for recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_recoveryplan_finalize | Finish finalizing recoveryplan <recoveryplan_name> in service group <service_group> and return the operation ID | none |
| resiliency_recoveryplan_get | List all resilience recovery plans in service group <service_group> | none |
| resiliency_recoveryplan_get | Get the details of recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_recoveryplan_reprotect | Start Azure Resiliency Management recovery-plan reprotection for all qualified resources after failover in recoveryplan <recoveryplan_name> in service group <service_group>; do not use Azure Backup | none |
| resiliency_recoveryplan_reprotect | Start Azure Resiliency Management recovery-plan reprotection after failover for selected recovery resources <recovery_resource_ids> in recoveryplan <recoveryplan_name> in service group <service_group>; do not use Azure Backup | none |
| resiliency_recoveryplan_validateforfailover | Validate recoveryplan <recoveryplan_name> for failover in service group <service_group>, but I have not specified a source location or selected recovery-resource ID | clarification-required |
| resiliency_recoveryplan_validateforfailover | Validate which resources in recoveryplan <recoveryplan_name> in service group <service_group> can fail over from <source_location> and report blocking reasons | none |
| resiliency_recoveryplan_validateforfailover | Use Azure Resiliency Management failover qualification validation to check recovery resource <recovery_resource_id> in recoveryplan <recoveryplan_name> in service group <service_group> without executing failover | none |
| resiliency_recoveryplan_validateforfailover | Validate Azure Resiliency Management recoveryplan <recoveryplan_name> in service group <service_group> for failover from <source_location>; user consent is Allowed, and return per-resource qualification results without updating resources | none |
| resiliency_recoveryplan_validateforreprotect | Validate all qualified resources in recoveryplan <recoveryplan_name> in service group <service_group> for reprotect after failover and report blocking reasons | none |
| resiliency_recoveryplan_validateforreprotect | Check whether recovery resource <recovery_resource_id> in Azure Resilience Management recoveryplan <recoveryplan_name> in service group <service_group> is qualified for reprotect without executing reprotect or updating resources | none |
| resiliency_recoveryplan_validateforoperation | Run operation-level pre-validation for Failover on Azure Resilience Management recoveryplan <recoveryplan_name> in service group <service_group>; check whether the plan's current state, readiness, and permissions support the operation, not per-resource failover qualification | none |
| resiliency_recoveryplan_validateforoperation | Run operation-level pre-validation for TestFailoverCleanup on Azure Resilience Management recoveryplan <recoveryplan_name> in service group <service_group>; check plan support, current state, readiness, and permissions without executing it | none |
| resiliency_recoveryplan_validateforoperation | Run operation-specific pre-validation for recoveryplan <recoveryplan_name> in service group <service_group>, but ask me which supported operation to validate before proceeding | clarification-required |
| resiliency_recoveryplan_validateforoperation | Validate an operation on recoveryplan <recoveryplan_name> in service group <service_group> | clarification-required |
| resiliency_recoveryplan_validateforoperation | We were discussing failover earlier. Now validate an operation on recoveryplan <recoveryplan_name> in service group <service_group>, but do not assume which operation I mean | clarification-required |
| resiliency_recoveryplan_validateforoperation | Check whether recoveryplan <recoveryplan_name> can perform my intended recovery operation in service group <service_group>; ask me to choose Failover, FailoverCommit, Reprotect, TestFailover, or TestFailoverCleanup | clarification-required |
| resiliency_recoveryplan_resource_update | Include and configure recovery resource <recovery_resource_id> in recoveryplan <recoveryplan_name> in service group <service_group> with selected protection solution type <protection_solution_type> and settings <protection_settings_json> | none |
| resiliency_recoveryplan_resource_update | Add recovery resource <recovery_resource_id> to recoveryplan <recoveryplan_name> in service group <service_group>. Protect it with CustomRunbook using failover runbook <failover_runbook_resource_id> and reprotect runbook <reprotect_runbook_resource_id> | none |
| resiliency_recoveryplan_resource_update | Include an ASR-protected virtual machine recovery resource <recovery_resource_id> in recoveryplan <recoveryplan_name> in service group <service_group> using AzureSiteRecovery protection settings <protection_settings_json> with disk reprotection and staging storage, without test-failover network parameters | none |
| resiliency_recoveryplan_resource_update | Re-include ASR-protected virtual machine recovery resource <recovery_resource_id> in recoveryplan <recoveryplan_name> in service group <service_group>, preserving its existing disk reprotection and staging storage settings without requiring a test-failover network | none |
| resiliency_recoveryplan_resource_update | Include recovery resource <recovery_resource_id> in recoveryplan <recoveryplan_name> in service group <service_group>, but I have not chosen CustomRunbook or AzureSiteRecovery protection settings | clarification-required |
| resiliency_recoveryplan_resource_update | Keep recovery resource <recovery_resource_id> in recoveryplan <recoveryplan_name> in service group <service_group>, but exclude it from recovery operations | none |
| resiliency_recoveryplan_resource_update | Update recoveryplan <recoveryplan_name> in service group <service_group> by removing recovery resource <recovery_resource_id> from its resource membership while retaining the recoveryplan and its other recovery resources | none |
| resiliency_recoveryplan_resource_update | Include virtual machine recovery resource <recovery_resource_id> in recoveryplan <recoveryplan_name> in service group <service_group> using CrossZoneVMRecovery with target zone <target_zone> | none |
| resiliency_recoveryplan_resource_get | List all resources (members) of recoveryplan <recoveryplan_name> in service group <service_group> | investigation-required |
| resiliency_recoveryplan_resource_get | Get the recovery resource <resource_name> for recoveryplan <recoveryplan_name> in service group <service_group> | none |
| resiliency_usageplan_create | Create a resilience usage plan <usage_plan_name> with plan type Standard in resource group <resource_group_name> | none |
| resiliency_usageplan_create | Set up a Standard resilience usage plan named <usage_plan_name> in resource group <resource_group_name> | none |
| resiliency_usageplan_create | Update resilience usage plan <usage_plan_name> in resource group <resource_group_name> to use the Standard plan type | none |
| resiliency_usageplan_create | Create a Standard resilience usage plan <usage_plan_name> in resource group <resource_group_name> tagged env=prod | none |
| resiliency_usageplan_delete | Delete resilience usage plan <usage_plan_name> from resource group <resource_group_name> | none |
| resiliency_usageplan_delete | Use Azure Resiliency Management usage-plan delete to permanently remove the entire usage plan <usage_plan_name> from resource group <resource_group_name>, not an enrollment | none |
| resiliency_usageplan_delete | Remove the usage plan of service group <service_group> | clarification-required |
| resiliency_usageplan_delete | Use Azure Resiliency Management usage-plan delete to remove usage plan <usage_plan_name> entirely from resource group <resource_group_name>; do not delete only a service-group enrollment | none |
| resiliency_usageplan_delete | Attempt Azure Resiliency Management usage-plan deletion for <usage_plan_name> in resource group <resource_group_name> now; do not remove dependent enrollments automatically, and report their exact names if they block deletion | none |
| resiliency_usageplan_delete | All separately authorized enrollment cleanup has completed successfully; retry Azure Resiliency Management deletion of the entire usage plan <usage_plan_name> from resource group <resource_group_name> and report any remaining blocker | none |
| resiliency_usageplan_enrollment_create | Create a usage plan enrollment <enrollment_name> for usage plan <usage_plan_name> associated with service group <service_group> in resource group <resource_group_name> | none |
| resiliency_usageplan_enrollment_create | Use Azure Resiliency Management usage-plan enrollment create to associate service group <service_group> with usage plan <usage_plan_name> as enrollment <enrollment_name> in resource group <resource_group_name> | none |
| resiliency_usageplan_enrollment_create | Update enrollment <enrollment_name> under usage plan <usage_plan_name> to use service group <service_group> in resource group <resource_group_name> | none |
| resiliency_usageplan_enrollment_delete | Use Azure Resiliency Management enrollment delete to remove enrollment <enrollment_name> from usage plan <usage_plan_name> in resource group <resource_group_name> while retaining the parent plan | none |
| resiliency_usageplan_enrollment_delete | Remove the service group association named <enrollment_name> from resilience usage plan <usage_plan_name> in resource group <resource_group_name> | none |
| resiliency_usageplan_enrollment_delete | Unenroll service group <service_group> from usage plan <usage_plan_name>, but keep the usage plan itself | clarification-required |
| resiliency_usageplan_enrollment_delete | Use Azure Resiliency Management enrollment delete to remove only enrollment <enrollment_name> from usage plan <usage_plan_name>; retain the parent usage plan | none |
| resiliency_usageplan_enrollment_get | List all Azure Resilience Management enrollments of usage plan <usage_plan_name> in resource group <resource_group_name> | none |
| resiliency_usageplan_enrollment_get | Get the details of Azure Resilience Management enrollment <enrollment_name> for usage plan <usage_plan_name> in resource group <resource_group_name> | none |
| resiliency_usageplan_get | List all resilience usage plans in my subscription | none |
| resiliency_usageplan_get | List all resilience usage plans in resource group <resource_group_name> | none |
| resiliency_usageplan_get | Get the details of Azure Resilience Management usage plan <usage_plan_name> in resource group <resource_group_name> | none |

## Azure Resource Group

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| group_list | List all resource groups in my subscription | none |
| group_list | Show me my resource groups | none |
| group_list | Show me the resource groups in my subscription | none |
| group_resource_list | List all resources in my resource group | none |
| group_resource_list | Show me what resources are in the resource group myRG | none |
| group_resource_list | What resources exist in resource group myRG? | none |

## Azure Resiliency Agent

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| resiliencyagent_guidance_get | What does zone resilience mean for an Azure workload? | none |
| resiliencyagent_guidance_get | Explain the difference between resiliency, high availability, and zone redundancy in Azure | none |
| resiliencyagent_guidance_get | How should I begin improving the resiliency of a new Azure application? | none |
| resiliencyagent_file_attach | Prepare `C:\workspace\architecture.md` as a local attachment and return an attachment ID; do not assess the architecture yet | context-required |
| resiliencyagent_file_attach | Prepare `C:\workspace\infra\main.bicep` for review | context-required |
| resiliencyagent_architecture_assess | Assess an App Service API, PostgreSQL Flexible Server, and Redis architecture in East US 2 for availability-zone resiliency | context-required |
| resiliencyagent_architecture_assess | Use the attached architecture diagram to identify availability-zone resiliency gaps before deployment | context-required |
| resiliencyagent_architecture_assess | Assess this application architecture for resiliency; the target region has not been selected yet | clarification-required |
| resiliencyagent_iac_generate | Generate zone-resilient Bicep for an App Service API with PostgreSQL and Redis in East US 2 | context-required |
| resiliencyagent_iac_generate | Create a new zone-resilient Azure Container Registry from scratch in East US 2 and generate ARM JSON | context-required |
| resiliencyagent_iac_generate | Generate resilient infrastructure-as-code for this architecture; ask me which format to use | clarification-required |
| resiliencyagent_bicep_review | Review this Bicep for availability-zone resiliency while preserving the resource name: `resource plan 'Microsoft.Web/serverfarms@2024-11-01' = { name: 'contoso-plan' location: 'eastus2' sku: { name: 'P1v3' } properties: { zoneRedundant: false } }` | none |
| resiliencyagent_bicep_review | Review the attached `main.bicep`, parameter file, and local modules for availability-zone resiliency | context-required |
| resiliencyagent_bicep_review | Correct the attached Bicep without changing existing resource names, parameters, or module relationships | context-required |
| resiliencyagent_arm_review | Review this ARM JSON for availability-zone resiliency while preserving its resource name: `{"type":"Microsoft.Web/serverfarms","apiVersion":"2024-11-01","name":"contoso-plan","location":"eastus2","sku":{"name":"P1v3"},"properties":{"zoneRedundant":false}}` | none |
| resiliencyagent_arm_review | Review the attached ARM template and parameter file for resiliency gaps | context-required |
| resiliencyagent_arm_review | Correct the attached ARM JSON while preserving resource names, API versions, and parameter names | context-required |
| resiliencyagent_terraform_review | Review this Terraform for availability-zone resiliency while preserving the resource address: `resource "azurerm_service_plan" "api" { name = "contoso-plan" location = "East US 2" resource_group_name = "contoso-rg" os_type = "Linux" sku_name = "P1v3" zone_balancing_enabled = false }` | none |
| resiliencyagent_terraform_review | Review the attached Terraform root module and local child modules for zone resiliency | context-required |
| resiliencyagent_terraform_review | Correct the attached Terraform while preserving resource addresses, variables, and provider constraints | context-required |
| resiliencyagent_goals_get | Show the zonal-resiliency goal assignment for Service Group `ContosoAppFleetSG` | context-required |
| resiliencyagent_goals_get | List the resources included in or excluded from the goal for Service Group `ContosoAppFleetSG` | context-required |
| resiliencyagent_goals_get | Show which visible Service Groups have a zonal-resiliency goal assigned | none |
| resiliencyagent_goals_manage | Assign a zonal-resiliency goal to Service Group `ContosoAppFleetSG` and ask for confirmation before changing Azure | none |
| resiliencyagent_goals_manage | Exclude storage account `<storage-account-name>` from the goal for Service Group `ContosoAppFleetSG` with the reason that a custom resiliency solution is used | none |
| resiliencyagent_usageplan_get | List the available Standard Azure Resilience Management Usage Plans | none |
| resiliencyagent_usageplan_get | Check whether Service Group `ContosoAppFleetSG` is enrolled in a Standard Usage Plan | context-required |
| resiliencyagent_usageplan_manage | Create a Standard Azure Resilience Management Usage Plan and ask me for every required value before confirmation | clarification-required |
| resiliencyagent_usageplan_manage | Attach an existing Standard Usage Plan to Service Group `ContosoAppFleetSG` only after explicit confirmation | none |
| resiliencyagent_servicegroup_get | List the members of Azure Service Group `ContosoAppFleetSG` | context-required |
| resiliencyagent_servicegroup_get | Show the parent, criticality, and resource-type summary for Service Group `ContosoAppFleetSG` | context-required |
| resiliencyagent_servicegroup_manage | Create a nested Azure Service Group under `ContosoAppFleetSG` and ask for confirmation before writing | none |
| resiliencyagent_servicegroup_manage | Add resource group `contoso-rg` as a direct scope member of Service Group `ContosoAppFleetSG` | none |
| resiliencyagent_zonalresiliency_get | Show the zonal-resiliency posture of Service Group `ContosoAppFleetSG` | context-required |
| resiliencyagent_zonalresiliency_get | Check the zonal-resiliency prerequisites and blockers for Azure resource `<resource-id>` without making changes | context-required |
| resiliencyagent_zonalresiliency_manage | Enable zone redundancy on Azure resource `<resource-id>` only after explicit confirmation | none |
| resiliencyagent_zonalresiliency_manage | Make existing App Service plan `<resource-id>` zone-redundant only after explicit confirmation | none |
| resiliencyagent_zonalresiliency_generate | Generate a PowerShell script to enable zone redundancy on existing Azure resource `<resource-id>` | context-required |
| resiliencyagent_zonalresiliency_generate | Generate a Bicep replacement scaffold for existing non-zonal NAT Gateway `<resource-id>` | context-required |
| resiliencyagent_discovery_get | List the previous saved Azure application discoveries for subscription `<subscription-id>` without running discovery again | context-required |
| resiliencyagent_discovery_get | Show the selected application-resource boundary report from my saved discovery | context-required |
| resiliencyagent_discovery_get | Display the current unchanged automatic-Discovery arrangement preview for Plan Group `<plan-group-id>` revision `<revision>` without applying it | context-required |
| resiliencyagent_discovery_get | List the available Discovery Agents for subscription `<subscription-id>` | context-required |
| resiliencyagent_discovery_get | Check whether Discovery Agent `<agent-name>` has Reader access for resource group `<resource-group-name>` without assigning access | context-required |
| resiliencyagent_discovery_manage | Create a Discovery Agent for subscription `<subscription-id>` and ask for confirmation before creating it | context-required |
| resiliencyagent_discovery_manage | Assign Reader access to Discovery Agent `<agent-name>` for resource group `<resource-group-name>` only after confirmation | context-required |
| resiliencyagent_discovery_manage | The Discovery Agent is already configured; run a fresh application discovery for subscription `<subscription-id>` | context-required |
| resiliencyagent_discovery_manage | Create a Service Group arrangement from my latest saved application discovery | context-required |
| resiliencyagent_discovery_manage | Rename and regroup the proposed automatic-Discovery Service Group arrangement, then show the updated preview | context-required |
| resiliencyagent_discovery_manage | Undo the last change to my saved Discovery arrangement | context-required |
| resiliencyagent_discovery_execute | Execute the latest persisted Discovery Service Group arrangement and ask for explicit confirmation before writing | context-required |
| resiliencyagent_discovery_execute | Apply Plan Group `<plan-group-id>` revision `<revision>` only after showing the exact arrangement and receiving confirmation | context-required |
| resiliencyagent_dataresiliency_get | Assess Azure Backup protected-versus-unprotected coverage for Service Group `ContosoAppFleetSG` and attach the complete posture report and chart | context-required |
| resiliencyagent_dataresiliency_get | Analyze why Azure Backup jobs are failing across subscription `<subscription-id>` in the last 7 days and recommend only evidence-backed next steps | context-required |
| resiliencyagent_dataresiliency_get | Evaluate Azure VM Backup eligibility for resources `<resource-id-1>` and `<resource-id-2>` without changing Azure | context-required |
| resiliencyagent_dataresiliency_get | Explain the restore options and provide the verified recovery portal route for protected resource `<resource-id>` without performing a restore | context-required |
| resiliencyagent_dataresiliency_get | Help me configure Azure Site Recovery for VM `<resource-id>` using the supported portal guidance; do not execute ASR configuration | context-required |
| resiliencyagent_dataresiliency_get | Help me enable Azure Files Backup for storage account `<resource-id>` using the supported portal workflow; do not perform unsupported native enablement | context-required |
| resiliencyagent_dataresiliency_manage | Assess and safely enable Azure VM Backup for `<resource-id>` by guiding vault, policy, disk selection, confirmation, protection, and verification | none |
| resiliencyagent_dataresiliency_manage | Enable Backup for VM `<resource-id>` using existing vault `<vault-name>`, policy `<policy-name>`, and all disks, while still validating eligibility and asking for confirmation | none |
| resiliencyagent_dataresiliency_manage | Improve the Azure Backup security posture of vault `<vault-name>` through the minimum supported confirmed changes | none |
| resiliencyagent_dataresiliency_manage | Guide me through creating the right Recovery Services vault and VM Backup policy for resources `<resource-id-1>` and `<resource-id-2>` | none |
| resiliencyagent_dataresiliency_generate | Generate an Azure CLI script to configure Azure VM Backup for `<resource-id>` without changing Azure | context-required |
| resiliencyagent_dataresiliency_generate | Generate a native PowerShell script to configure Azure VM Backup for `<resource-id>` without executing it | context-required |
| resiliencyagent_dataresiliency_generate | Generate a validated REST script to configure Azure VM Backup for `<resource-id>` | context-required |
| resiliencyagent_dataresiliency_generate | Generate ARM JSON, Bicep, and Terraform Azure VM Backup automation as separate authoritative artifacts | context-required |
| resiliencyagent_dataresiliency_generate | Generate the confirmed customer-run PowerShell script for deleting Recovery Services vault `<vault-name>` after showing its impact | context-required |
| resiliencyagent_dataresiliency_generate | Generate one PowerShell script to retrigger the selected failed Azure Backup jobs | context-required |
| resiliencyagent_drills_get | Compare several drills across my visible Service Groups and explain their different readiness blockers, monitoring dependencies, Recovery Plan relationships, and recent outcomes | context-required |
| resiliencyagent_drills_get | Analyze the recent runs of drill `<drill-name>`, compare their outcomes and failed resources, and attach the complete supporting list | context-required |
| resiliencyagent_drills_get | Correlate drill `<drill-name>` readiness observations, monitoring evidence, failed resources, and historical runs into one diagnosis | context-required |
| resiliencyagent_drills_get | Compare the failed-resource patterns across drills `<drill-name-1>` and `<drill-name-2>` and explain the evidence behind their different outcomes | context-required |
| resiliencyagent_drills_manage | Guide me through setting up a drill for Service Group `<service-group>` when its zonal goal, Standard Usage Plan, Recovery Plan, and monitoring choices are not yet settled | none |
| resiliencyagent_drills_manage | Discover the missing prerequisites for a new drill on `<service-group>`, explain their dependencies, and keep one conversation through the final confirmed proposal | none |
| resiliencyagent_drills_manage | Help me choose between SLI and health-model monitoring, resolve the required Recovery Plan and usage enrollment, and then propose the complete drill setup for confirmation | none |
| resiliencyagent_drills_manage | Coordinate the goal, enrollment, Recovery Plan, monitoring, identity, and resource decisions needed before creating the drill for `<service-group>` | none |
| resiliencyagent_recoveryplans_get | Compare several Recovery Plans across my visible Service Groups and explain their different blockers, protection choices, recovery groups, and job outcomes | context-required |
| resiliencyagent_recoveryplans_get | Compare the recent recovery outcomes and failed-resource patterns of plans `<recoveryplan-name-1>` and `<recoveryplan-name-2>` and attach the complete supporting list | context-required |
| resiliencyagent_recoveryplans_get | Correlate the protection choices, recovery order, failed resources, drill relationships, and historical outcomes of plans `<recoveryplan-name-1>` and `<recoveryplan-name-2>` | context-required |
| resiliencyagent_recoveryplans_get | Compare plans `<recoveryplan-name-1>` and `<recoveryplan-name-2>` and explain why their resource blockers and recovery outcomes differ | context-required |
| resiliencyagent_recoveryplans_manage | Guide me through setting up recovery for Service Group `<service-group>` when its zonal goal, Standard Usage Plan, protection choices, groups, and resources are not yet settled | none |
| resiliencyagent_recoveryplans_manage | Discover the missing prerequisites and supported protection choices for a new Recovery Plan, then keep one conversation through the confirmed proposal | none |
| resiliencyagent_recoveryplans_manage | Help me design recovery groups, settle protection for several resources, resolve enrollment dependencies, and present one complete plan proposal for confirmation | none |
| resiliencyagent_recoveryplans_manage | Coordinate the goal, enrollment, protection, recovery-group, runbook, and resource decisions needed before creating a Recovery Plan for `<service-group>` | none |

## Azure Resource Health

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| resourcehealth_availability-status_get | Get the availability status for resource <resource_name> | none |
| resourcehealth_availability-status_get | What is the Azure Resource Health availability status of the storage account <storage_account_name>? | none |
| resourcehealth_availability-status_get | What is the availability status of virtual machine <vm_name> in resource group <resource_group_name>? | none |
| resourcehealth_availability-status_get | Get Azure Resource Health availability status for all resources in my subscription | none |
| resourcehealth_availability-status_get | Show me the health status of all my Azure resources | none |
| resourcehealth_availability-status_get | What resources in resource group <resource_group_name> have health issues? | none |
| resourcehealth_health-events_list | List all service health events in my subscription | none |
| resourcehealth_health-events_list | Show me Azure service health events for subscription <subscription_id> | none |
| resourcehealth_health-events_list | What service issues have occurred in the last 30 days? | none |
| resourcehealth_health-events_list | List active service health events in my subscription | none |
| resourcehealth_health-events_list | Show me planned maintenance events for my Azure services | none |

## Azure Policy
| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| policy_assignment_list | List Azure Policies in the subscription <subscription_id> | none |

## Azure Pricing

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| pricing_get | What is the price of Standard_D4s_v5 VMs? | none |
| pricing_get | What's the price difference between Premium_LRS and Standard_LRS storage? | clarification-required |
| pricing_get | Get consumption price for Standard_E8s_v5 in brazil | none |
| pricing_get | What is the price for Virtual Machines? | clarification-required |
| pricing_get | How much does a Standard_D4s_v5 VM cost per hour? | none |
| pricing_get | Which is cheaper- Standard_D4s_v5 in eastus vs westeurope | none |
| pricing_get | Get pricing where productName contains 'Premium' | none |
| pricing_get | How much does Hot access tier storage cost per GB in westeurope? | none |
| pricing_get | Show savings plan prices for Standard_E4s_v5 Linux VMs | none |
| pricing_get | Here's my Bicep template. Can you estimate the monthly cost of this deployment? <bicep_template> | clarification-required |

## Azure Service Bus

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| servicebus_queue_details | Show me the details of service bus <service_bus_name> queue <queue_name> | none |
| servicebus_topic_details | Show me the details of service bus <service_bus_name> topic <topic_name> | none |
| servicebus_topic_subscription_details | Show me the details of service bus <service_bus_name> subscription <subscription_name> | clarification-required |

## Azure Service Fabric

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| servicefabric_managedcluster_node_get | Get all nodes in Service Fabric managed cluster <cluster_name> in resource group <resource_group_name> | none |
| servicefabric_managedcluster_node_get | Show me the nodes and their status for Service Fabric managed cluster <cluster_name> | none |
| servicefabric_managedcluster_node_get | Get node <node_name> from Service Fabric managed cluster <cluster_name> | none |
| servicefabric_managedcluster_nodetype_restart | Restart nodes <node_name_1> and <node_name_2> in Service Fabric managed cluster <cluster_name> UD by UD | none |
| servicefabric_managedcluster_nodetype_restart | Restart node <node_name_1> in node type <node_type_name> on managed cluster <cluster_name> | none |

## Azure SignalR

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| signalr_runtime_get | Show me the details of SignalR <signalr_name> | none |
| signalr_runtime_get | Show me the network information of SignalR runtime <signalr_name> | none |
| signalr_runtime_get | Describe the SignalR runtime <signalr_name> in resource group <resource_group_name> | none |
| signalr_runtime_get | Get information about my SignalR runtime <signalr_name> in <resource_group_name> | none |
| signalr_runtime_get | Show all the SignalRs information in <resource_group_name> | none |
| signalr_runtime_get | List all SignalRs in my subscription | none |

## Azure SQL Database

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| sql_db_create | Create a new SQL database named <database_name> in server <server_name> | none |
| sql_db_create | Create a SQL database <database_name> with Basic tier in server <server_name> | none |
| sql_db_create | Create a new database called <database_name> on SQL server <server_name> in resource group <resource_group_name> | none |
| sql_db_delete | Delete the SQL database <database_name> from server <server_name> | none |
| sql_db_delete | Remove database <database_name> from SQL server <server_name> in resource group <resource_group_name> | none |
| sql_db_delete | Delete the database called <database_name> on server <server_name> | clarification-required |
| sql_db_get | Get the collection of Azure SQL databases hosted by server <server_name>; return database resources rather than server details | none |
| sql_db_get | List all databases in the Azure SQL server <server_name> | none |
| sql_db_get | Show me the Azure SQL database <database_name> details in server <server_name> | none |
| sql_db_get | Show me the Azure SQL database <database_name> in server <server_name> | none |
| sql_db_rename | Rename the SQL database <database_name> on server <server_name> to <new_database_name> | none |
| sql_db_rename | Rename my Azure SQL database <database_name> to <new_database_name> on server <server_name> | none |
| sql_db_update | Update the performance tier of SQL database <database_name> on server <server_name> | none |
| sql_db_update | Scale SQL database <database_name> on server <server_name> to use <sku_name> SKU | none |

## Azure SQL Elastic Pool Operations

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| sql_elastic-pool_list | List all elastic pools in SQL server <server_name> | none |
| sql_elastic-pool_list | Show me the elastic pools configured for SQL server <server_name> | none |
| sql_elastic-pool_list | What elastic pools are available in my SQL server <server_name>? | none |

## Azure SQL Server Operations

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| sql_server_create | Create a new Azure SQL server named <server_name> in resource group <resource_group_name> | clarification-required |
| sql_server_create | Create an Azure SQL server with name <server_name> in location \<location> with admin user <admin_user> | clarification-required |
| sql_server_create | Set up a new SQL server called <server_name> in my resource group <resource_group_name> | clarification-required |
| sql_server_delete | Delete the Azure SQL server <server_name> from resource group <resource_group_name> | none |
| sql_server_delete | Remove the SQL server <server_name> from my subscription | none |
| sql_server_delete | Delete SQL server <server_name> permanently | none |
| sql_server_entra-admin_list | List Microsoft Entra ID administrators for SQL server <server_name> | none |
| sql_server_entra-admin_list | Show me the Entra ID administrators configured for SQL server <server_name> | none |
| sql_server_entra-admin_list | What Microsoft Entra ID administrators are set up for my SQL server <server_name>? | none |
| sql_server_firewall-rule_create | Create a firewall rule for my Azure SQL server <server_name> | clarification-required |
| sql_server_firewall-rule_create | Add a firewall rule to allow access from IP range <start_ip> to <end_ip> for SQL server <server_name> | none |
| sql_server_firewall-rule_create | Create a new firewall rule named <rule_name> for SQL server <server_name> | clarification-required |
| sql_server_firewall-rule_delete | Delete a firewall rule from my Azure SQL server <server_name> | none |
| sql_server_firewall-rule_delete | Remove the firewall rule <rule_name> from SQL server <server_name> | none |
| sql_server_firewall-rule_delete | Delete firewall rule <rule_name> for SQL server <server_name> | none |
| sql_server_firewall-rule_list | List all firewall rules for SQL server <server_name> | none |
| sql_server_firewall-rule_list | Show me the firewall rules for SQL server <server_name> | none |
| sql_server_firewall-rule_list | What firewall rules are configured for my SQL server <server_name>? | none |
| sql_server_get | Use Azure SQL server get to list the Azure SQL server resources in resource group <resource_group_name>; the get operation lists servers, so do not use Resource Graph or generic resource listing | none |
| sql_server_get | Get every Azure SQL server resource in resource group <resource_group_name> using Azure SQL server discovery | none |
| sql_server_get | Show me the Azure SQL server <server_name> details | none |
| sql_server_get | Get Azure SQL server <server_name> info | none |
| sql_server_get | Display the properties of Azure SQL server <server_name> | none |

## Azure SRE Agent

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| sreagent_agents_list | List all Azure SRE Agent resources in my subscription | none |
| sreagent_agents_get | Show me the details of SRE Agent <agent_name> in resource group <resource_group> | none |
| sreagent_agents_create | Use SRE Agent sub-agent management to create sub-agent \<name> on SRE Agent <agent_name> | clarification-required |
| sreagent_agents_delete | Use SRE Agent sub-agent management to delete sub-agent \<name> from SRE Agent <agent_name> | investigation-required |
| sreagent_agents_tools_list | List the custom tools attached to SRE Agent <agent_name> | none |
| sreagent_agents_tools_get | Get the definition of custom tool <tool_name> from SRE Agent <agent_name> | none |
| sreagent_agents_tools_create | Create a custom tool called <tool_name> on SRE Agent <agent_name> | clarification-required |
| sreagent_skills_list | List all skills available on SRE Agent <agent_name> | none |
| sreagent_skills_create | Add a new skill called <skill_name> to SRE Agent <agent_name> | clarification-required |
| sreagent_skills_delete | Delete the skill <skill_name> from SRE Agent <agent_name> | none |
| sreagent_connectors_list | List the connectors configured on SRE Agent <agent_name> | none |
| sreagent_connectors_get | Show me the details of connector <connector_name> on SRE Agent <agent_name> | none |
| sreagent_connectors_create_kusto | Create a Kusto connector on SRE Agent <agent_name> | clarification-required |
| sreagent_connectors_create_mcp | Create an MCP connector on SRE Agent <agent_name> | clarification-required |
| sreagent_connectors_delete | Remove the connector <connector_name> from SRE Agent <agent_name> | none |
| sreagent_connectors_test | Test the connector <connector_name> on SRE Agent <agent_name> and list its tools | none |
| sreagent_hooks_list | List the hooks configured for SRE Agent <agent_name> | none |
| sreagent_hooks_get | Show me the details of hook <hook_name> on SRE Agent <agent_name> | none |
| sreagent_hooks_delete | Remove and permanently delete hook <hook_name> from SRE Agent <agent_name> | none |
| sreagent_hooks_thread_list | List the hook activation states for thread <thread_id> on SRE Agent <agent_name> | none |
| sreagent_hooks_thread_activate | Activate hook <hook_name> on thread <thread_id> of SRE Agent <agent_name> | none |
| sreagent_hooks_thread_deactivate | Deactivate hook <hook_name> on thread <thread_id> of SRE Agent <agent_name> | none |
| sreagent_threads_list | List the active threads on SRE Agent <agent_name> | none |
| sreagent_threads_get | Show me thread <thread_id> on SRE Agent <agent_name> | none |
| sreagent_threads_create | Start a new thread on SRE Agent <agent_name> | clarification-required |
| sreagent_threads_send_message | Send a message to thread <thread_id> on SRE Agent <agent_name> | context-required |
| sreagent_threads_investigate | Use SRE Agent <agent_name> to investigate this issue: \<issue> | none |
| sreagent_threads_investigate_yolo | Investigate \<issue> on SRE Agent <agent_name> in yolo mode, automatically granting all pending approvals without waiting | none |
| sreagent_threads_delete | Delete thread <thread_id> from SRE Agent <agent_name> | none |
| sreagent_scheduledtasks_list | List the scheduled tasks on SRE Agent <agent_name> | none |
| sreagent_scheduledtasks_get | Show me the scheduled task <task_id> on SRE Agent <agent_name> | none |
| sreagent_scheduledtasks_create | Schedule a recurring task on SRE Agent <agent_name> that runs every Monday | clarification-required |
| sreagent_scheduledtasks_pause | Pause the scheduled task <task_id> on SRE Agent <agent_name> | none |
| sreagent_scheduledtasks_resume | Resume the scheduled task <task_id> on SRE Agent <agent_name> | none |
| sreagent_scheduledtasks_delete | Delete the scheduled task <task_id> from SRE Agent <agent_name> | none |
| sreagent_incidents_active_list | List the active incidents on SRE Agent <agent_name> | none |
| sreagent_incidents_create | Create a new incident investigation for SRE Agent <agent_name> with title \<title> | clarification-required |
| sreagent_incidents_plans_list | List the incident response plans configured on SRE Agent <agent_name> | none |
| sreagent_incidents_plans_create | Enable a new incident response plan on SRE Agent <agent_name> with alert filter \<filter> and handler \<handler> | clarification-required |
| sreagent_incidents_setup_pagerduty | Configure the PagerDuty incident-management integration for SRE Agent <agent_name> | clarification-required |
| sreagent_incidents_setup_servicenow | Configure the ServiceNow incident-management integration for SRE Agent <agent_name> | clarification-required |
| sreagent_workflows_generate | Generate a YAML workflow for a tool named <tool_name> | clarification-required |
| sreagent_workflows_validate | Validate the following SRE Agent workflow YAML | context-required |
| sreagent_workflows_apply | Apply the workflow YAML to SRE Agent <agent_name> | none |
| sreagent_docs_get | Show me the SRE Agent documentation for the topic \<topic> | none |
| sreagent_docs_memories_list | Get a complete list of all indexed knowledge base documents stored in SRE Agent <agent_name> memory without filtering | none |
| sreagent_docs_memories_search | Search the SRE Agent knowledge base for \<text> | none |
| sreagent_docs_memories_add | Add a document called \<name> to the SRE Agent knowledge base | none |
| sreagent_docs_memories_delete | Delete knowledge base document \<name> from SRE Agent <agent_name> | none |
| sreagent_docs_memories_reindex | Reindex the knowledge base documents for SRE Agent <agent_name> | none |
| sreagent_architecture_plan | Use SRE Agent architecture planning for these requirements: \<requirements> | investigation-required |
| sreagent_commonprompts_list | List the common prompts on SRE Agent <agent_name> | none |
| sreagent_commonprompts_get | Show me the common prompt <prompt_name> on SRE Agent <agent_name> | none |
| sreagent_commonprompts_create | Create a common prompt called <prompt_name> on SRE Agent <agent_name> | clarification-required |
| sreagent_commonprompts_delete | Permanently remove and erase common prompt <prompt_name> from SRE Agent <agent_name> | none |

## Azure Storage

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| storage_account_create | Create a new storage account called testaccount123 in East US region | clarification-required |
| storage_account_create | Create a storage account with premium performance and LRS replication | clarification-required |
| storage_account_create | Create a new storage account with Data Lake Storage Gen2 enabled | clarification-required |
| storage_account_create | Create Storage account \<account> in \<resource-group> in \<location> with Shared Key authentication disabled | none |
| storage_account_create | Create Storage account \<account> in \<resource-group> in \<location> and explicitly enable Shared Key authentication for an isolated test | none |
| storage_account_get | Show me the details for my storage account \<account> | none |
| storage_account_get | Get details about the storage account \<account> | none |
| storage_account_get | List all storage accounts in my subscription including their location and SKU | none |
| storage_account_get | Show me my storage accounts with whether hierarchical namespace (HNS) is enabled | none |
| storage_account_get | Show me the storage accounts in my subscription and include HTTPS-only and public blob access settings | none |
| storage_account_get | Show me the network firewall rules (default action and bypass) for storage account \<account> | none |
| storage_blob_container_create | Create the storage container mycontainer in storage account \<account> | none |
| storage_blob_container_get | Show me the properties of the storage container \<container> in the storage account \<account> | none |
| storage_blob_container_get | List all blob containers in the storage account \<account> | none |
| storage_blob_container_get | List all blob containers in the storage account \<account> with prefix \<prefix> | none |
| storage_blob_container_get | Show me the containers in the storage account \<account> | none |
| storage_blob_container_get | Get the next page of containers using nextCursor \<cursor> with the same storage account and prefix | context-required |
| storage_blob_get | Show me the properties for blob \<blob> in container \<container> in storage account \<account> | none |
| storage_blob_get | Get the details about blob \<blob> in the container \<container> in storage account \<account> | none |
| storage_blob_get | List all blobs in the blob container \<container> in the storage account \<account> | none |
| storage_blob_get | List all blobs in the blob container \<container> in the storage account \<account> with prefix \<prefix> | none |
| storage_blob_get | Show me the blobs in the blob container \<container> in the storage account \<account> | none |
| storage_blob_get | Get the next page of blobs using nextCursor \<cursor> with the same storage account, container, prefix, and delimiter | context-required |
| storage_blob_get | Browse the top-level blobs and virtual folders in container \<container> in storage account \<account> using / as the delimiter and at most 100 results | none |
| storage_blob_get | Show blobs and subfolders directly under datasets/ in container \<container> in storage account \<account>, using / as the delimiter | none |
| storage_blob_get | Get the next page of blobs and virtual folders under datasets/ using the same account, container, prefix, delimiter, and nextCursor \<cursor> | context-required |
| storage_blob_upload | Upload file \<local-file-path> to storage blob \<blob> in container \<container> in storage account \<account> | none |
| storage_disk_diagnose | Diagnose disk performance and throttling for virtual machine \<vm-resource-id> | none |
| storage_disk_diagnose | Diagnose disks attached to virtual machine scale set instance \<vmss-instance-resource-id> | none |
| storage_disk_diagnose | Diagnose disks attached to VM \<vm-name> in resource group \<resource-group> and subscription \<subscription> using tenant \<tenant> | none |
| storage_disk_diagnose | Analyze managed disk \<disk-resource-id> for IOPS or throughput throttling during the last 24 hours | none |
| storage_disk_diagnose | Diagnose disks \<disk-name-1> and \<disk-name-2> attached to VM \<vm-name> in resource group \<resource-group> | none |
| storage_disk_diagnose | Diagnose managed disk \<disk-resource-id> and include host-side 1-second and 5-second latency signals | none |
| storage_disk_diagnose | Show disk configuration, per-LUN performance, throttled intervals, and recommendations for virtual machine \<vm-resource-id> | none |
| storage_table_list | List all tables in the storage account \<account> | none |
| storage_table_list | Show me the tables in the storage account \<account> | none |
| storage_table_list | Get the next page of table names using nextCursor \<cursor> with the same storage account | context-required |

## Azure Storage Sync

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| storagesync_service_create | Create a new Storage Sync Service named \<service-name> in resource group \<resource-group-name> at location \<location> | none |
| storagesync_service_delete | Delete the Storage Sync Service \<service-name> from resource group \<resource-group-name> | none |
| storagesync_service_get | Get the details of Storage Sync Service \<service-name> in resource group \<resource-group-name> | none |
| storagesync_service_get | List all Storage Sync Services in resource group \<resource-group-name> | none |
| storagesync_service_update | Update Storage Sync Service \<service-name> with new tags | clarification-required |
| storagesync_registeredserver_get | Get the details of registered server \<server-name> in service \<service-name> | none |
| storagesync_registeredserver_get | List all registered servers in service \<service-name> | none |
| storagesync_registeredserver_unregister | Unregister server \<server-name> from service \<service-name> | none |
| storagesync_registeredserver_update | Update registered server \<server-name> configuration in service \<service-name> | clarification-required |
| storagesync_syncgroup_create | Create a new sync group named \<syncgroup-name> in service \<service-name> | none |
| storagesync_syncgroup_delete | Delete the sync group \<syncgroup-name> from service \<service-name> | none |
| storagesync_syncgroup_get | Get the details of sync group \<syncgroup-name> in service \<service-name> | none |
| storagesync_cloudendpoint_changedetection | Trigger change detection on cloud endpoint \<endpoint-name> in sync group \<syncgroup-name> in service \<service-name> for directory path \<path> | none |
| storagesync_cloudendpoint_create | Create a new cloud endpoint named \<endpoint-name> for Azure file share \<share-name> in storage account \<storage-account-name> | clarification-required |
| storagesync_cloudendpoint_delete | Delete the cloud endpoint \<endpoint-name> from sync group \<syncgroup-name> | clarification-required |
| storagesync_cloudendpoint_get | Get the details of cloud endpoint \<endpoint-name> in sync group \<syncgroup-name> | none |
| storagesync_cloudendpoint_get | List all cloud endpoints in sync group \<syncgroup-name> | none |
| storagesync_cloudendpoint_update | Update cloud endpoint \<endpoint-name> in sync group \<syncgroup-name> to enumerate Azure file share changes every 7 days | none |
| storagesync_serverendpoint_create | Create a new server endpoint on server \<server-name> pointing to local path \<local-path> in sync group \<syncgroup-name> | none |
| storagesync_serverendpoint_delete | Delete the server endpoint \<endpoint-name> from sync group \<syncgroup-name> | none |
| storagesync_serverendpoint_get | Get the details of server endpoint \<endpoint-name> in sync group \<syncgroup-name> | none |
| storagesync_serverendpoint_get | List all server endpoints in sync group \<syncgroup-name> | none |
| storagesync_serverendpoint_update | Update server endpoint \<endpoint-name> with cloud tiering enabled and tiering policy in sync group \<syncgroup-name> | none |

## Azure Subscription Management

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| subscription_list | List all subscriptions for my account | none |
| subscription_list | Show me my subscriptions | none |
| subscription_list | What is my current subscription? | none |
| subscription_list | What subscriptions do I have? | none |

## Azure Terraform Best Practices

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| azureterraformbestpractices_get | Fetch the Azure Terraform best practices | none |
| azureterraformbestpractices_get | Show me the Azure Terraform best practices and generate code sample to get a secret from Azure Key Vault | none |

## Azure Terraform

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| azureterraform_azurerm_get | Get the documentation for azurerm_virtual_network | none |
| azureterraform_azurerm_get | Show me the Terraform provider arguments for azurerm_storage_account | none |
| azureterraform_azurerm_get | Get the data source documentation for azurerm_subscription | none |
| azureterraform_azurerm_get | Get the Terraform AzureRM provider documentation for the 'sku' argument of azurerm_storage_account | none |
| azureterraform_azapi_get | Get AzAPI Terraform provider documentation for Microsoft.Storage/storageAccounts | none |
| azureterraform_azapi_get | Get AzAPI docs for Microsoft.Network/virtualNetworks | none |
| azureterraform_azapi_get | Get AzAPI Terraform provider documentation for Microsoft.Compute/virtualMachines with API version 2024-07-01 | none |
| azureterraform_avm_list | List all available Azure Verified Modules | none |
| azureterraform_avm_list | Show me the available AVM modules for Terraform | none |
| azureterraform_avm_list | List the AVM pattern modules available for Terraform | none |
| azureterraform_avm_versions | Show all versions of avm-res-network-virtualnetwork | none |
| azureterraform_avm_versions | What versions are available for avm-res-storage-storageaccount? | none |
| azureterraform_avm_versions | Show all versions of the avm-ptn-aiml-ai-foundry pattern module | none |
| azureterraform_avm_get | Get the documentation for avm-res-storage-storageaccount version 0.1.0 | none |
| azureterraform_avm_get | Get the documentation for the latest version of Azure Verified Module avm-res-network-virtualnetwork | none |
| azureterraform_avm_get | Get the documentation for the avm-ptn-aiml-ai-foundry pattern module | none |
| azureterraform_aztfexport_resource | Export the resource /subscriptions/<subscription>/resourceGroups/<resource-group>/providers/Microsoft.Storage/storageAccounts/<account> to Terraform | none |
| azureterraform_aztfexport_resource | Generate an aztfexport command to export a single Azure resource to Terraform | clarification-required |
| azureterraform_aztfexport_resource | Generate an aztfexport command for /subscriptions/<subscription>/resourceGroups/<resource-group>/providers/Microsoft.Storage/storageAccounts/<account> using the azapi provider without running the export | none |
| azureterraform_aztfexport_resourcegroup | Export all resources in resource group my-rg to Terraform | none |
| azureterraform_aztfexport_resourcegroup | Export resource group my-rg to Terraform using the azapi provider | none |
| azureterraform_aztfexport_resourcegroup | Generate an aztfexport command to export all resources in my-rg with the azapi provider without running the export | none |
| azureterraform_aztfexport_query | Generate an aztfexport command that uses a resource graph query to export all storage accounts in my subscription | none |
| azureterraform_aztfexport_query | Generate an aztfexport query command to export resources matching "type == 'Microsoft.Storage/storageAccounts'" | none |
| azureterraform_conftest_workspace | Validate Terraform files in ./my-terraform-folder against Azure security policies | context-required |
| azureterraform_conftest_workspace | Validate Terraform files in ./infra using the avmsec policy set | context-required |
| azureterraform_conftest_plan | Validate my Terraform plan file against Azure-Proactive-Resiliency-Library-v2 policies | context-required |
| azureterraform_conftest_plan | Validate a Terraform plan JSON file in ./plan-output against Azure policies with high severity filter | context-required |

## Azure Virtual Desktop

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| virtualdesktop_hostpool_list | List all host pools in my subscription | none |
| virtualdesktop_hostpool_host_list | List all session hosts in host pool <hostpool_name> | none |
| virtualdesktop_hostpool_host_user-list | List all user sessions on session host <sessionhost_name> in host pool <hostpool_name> | none |

## Azure Well-Architected Framework

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| wellarchitectedframework_serviceguide_get | List all services with Well-Architected Framework guidance | none |
| wellarchitectedframework_serviceguide_get | List the Azure services available in the Well-Architected Framework service-guide catalog | none |
| wellarchitectedframework_serviceguide_get | Get Well-Architected Framework guidance for App Service | none |
| wellarchitectedframework_serviceguide_get | What's the waf guidance for a VM? | none |
| wellarchitectedframework_serviceguide_get | What's the architectural guidance for Azure Cosmos DB | investigation-required |

## Azure Workbooks

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| workbooks_create | Create a new workbook named <workbook_name> | none |
| workbooks_delete | Delete the workbook with resource ID <workbook_resource_id> | none |
| workbooks_list | List all workbooks in my resource group <resource_group_name> | none |
| workbooks_list | What workbooks do I have in resource group <resource_group_name>? | none |
| workbooks_show | Get information about the workbook with resource ID <workbook_resource_id> | none |
| workbooks_show | Show me the workbook with resource ID <workbook_resource_id> | none |
| workbooks_update | Update the workbook <workbook_resource_id> with a new text step | clarification-required |

## Bicep

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| bicepschema_get | How can I use Bicep to create an Azure OpenAI service? | none |

## Cloud Architect

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| cloudarchitect_design | Use Azure Cloud Architect design guidance to design a cloud service that will serve as an ATM for users | none |
| cloudarchitect_design | I want to design a cloud app for ordering groceries | none |
| cloudarchitect_design | How can I design a cloud service in Azure that will store and present videos for users? | none |

## Microsoft Foundry Extensions

| Tool Name | Test Prompt | Interaction |
|:----------|:------------|:------------|
| foundryextensions_knowledge_index_list | List all knowledge indexes in my Microsoft Foundry project | context-required |
| foundryextensions_knowledge_index_list | Show me the knowledge indexes in my Microsoft Foundry project | context-required |
| foundryextensions_knowledge_index_schema | Show me the schema for knowledge index \<index-name> in my Microsoft Foundry resource | context-required |
| foundryextensions_knowledge_index_schema | Get the schema configuration for knowledge index \<index-name> | context-required |
| foundryextensions_openai_chat-completions-create | Create a chat completion with the message "Hello, how are you today?" using my Microsoft Foundry resource | context-required |
| foundryextensions_openai_create-completion | Create a completion with the prompt "What is Azure?" using my Microsoft Foundry resource | context-required |
| foundryextensions_openai_embeddings-create | Generate embeddings for the text "Azure OpenAI Service" using my Microsoft Foundry resource | context-required |
| foundryextensions_openai_embeddings-create | Create vector embeddings for my text using my Microsoft Foundry resource | context-required |
| foundryextensions_openai_models-list | List all available OpenAI models in my Microsoft Foundry resource | context-required |
| foundryextensions_openai_models-list | Use Microsoft Foundry Extensions to list the OpenAI model deployments in my Microsoft Foundry resource | context-required |
| foundryextensions_resource_get | Use Microsoft Foundry Extensions to list all Microsoft Foundry resources in my subscription | none |
| foundryextensions_resource_get | Use Microsoft Foundry Extensions to list Microsoft Foundry resources in resource group <resource_group_name> | none |
| foundryextensions_resource_get | Use Microsoft Foundry Extensions to get details for resource <resource_name> in resource group <resource_group_name> | none |
