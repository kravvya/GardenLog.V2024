# Excel to garden plan through GardenLog MCP

Status: proposed, design only. The workbook format and two import tools below are new. The API routes and event paths describe the current checkout.

## Decision

Give the workbook to chat, **not** to the GardenLog server. Chat reads one worksheet, confirms the target garden plan and previews the changes. After approval it submits **one planting at a time**, in worksheet order. GardenLog MCP resolves existing catalog records, creates only approved missing records, then adds the planting through the same APIs as GardenLogWeb.

A catalog plant (e.g. Tomato) is shared, a variety (e.g. Roma) belongs to that plant, and a planting belongs to the user's selected harvest cycle. Creating a plant alone neither adds it to a plan nor gives it a grow instruction. A new plant needs a usable instruction before it can be planted. Reuse the plant across rows, varieties and seasons.

No bulk database writes, browser automation, separate import API, direct event publication by MCP, or new scheduling logic. No edits to existing records, new plans, bed placement, vendor creation or historical activity import in this version.

## What MCP supports today

The [registered tool assembly](../../src/GardenLog.Mcp/GardenLog.Mcp.Application/Tools) exposes 11 read tools:

| Area | Tools | Use during import |
| --- | --- | --- |
| Catalog | `search_plants`, `get_plant_details` | Find candidates and inspect grow instructions. Search is limited substring matching, not proof of absence. |
| Target | `get_current_harvest_cycle`, `search_harvest_cycles`, `get_garden_details` | Offer the current cycle as a suggestion; confirm garden, cycle name and ID. |
| Plantings | `get_plant_harvest_cycles`, `get_harvest_cycle_plants_summary`, `search_plant_harvest_summaries` | Inspect existing plantings. Use full records, not summary labels, to compare IDs. |
| Follow-up | `get_plant_schedule`, `get_garden_bed_history`, `get_worklog_history` | Inspect results and history. None creates a planting or fires its events. |

There is no workbook reader, dedicated variety lookup tool or write tool. The [MCP host](../../src/GardenLog.Mcp/GardenLog.Mcp.Api/Program.cs) discovers tools from the application assembly and registers typed HTTP clients with user bearer-token forwarding. Extend that path. Do not give chat database access or substitute a privileged service identity.

## Suggested workbook

Start with a sheet called **Plantings**, one header row, no merged cells. The target plan is selected once in chat, not read from cells. A short sheet is sufficient for existing records:

| RowKey | PlantName | VarietyName | PlantingMethod | HarvestSeason | DesiredNumberOfPlants | SeedVendorName | Notes |
| --- | --- | --- | --- | --- | ---: | --- | --- |
| P001 | Tomato | Roma | Indoors | Summer | 6 | High Mowing | For sauce |
| P002 | Tomato | Sungold | Transplant | Early Summer | 2 | | |
| P003 | Radish | | Direct sow | Spring | 12 | Saved seed | |

`SeedVendorName` is optional. Enter one name from **Seed Vendors** or leave it blank for no seed source. No vendor ID is needed in Excel. The source belongs to this planting, not to the shared plant or variety.

Names are illustrative, not claims about the live catalog. Require `PlantName`, `PlantingMethod` and one desired `HarvestSeason`. **No grow instruction name is needed.** Use a unique, stable text `RowKey` for resume; if absent, chat assigns keys and keeps the mapping with the report. Retain the original Excel row number for corrections. Blank variety means **no variety**, never "pick one". Quantity is optional; require a positive whole number if supplied. Blank notes become an empty string (maximum 1,000 characters).

**Append columns only where creation is needed.** They can be on the same row; later rows can reference the same approved definition by name. Preview groups shared definitions and blocks conflicting values before writing. For a small number of missing fields chat can collect corrections instead of requiring a new workbook.

| Missing record | Additional columns | Rules |
| --- | --- | --- |
| Plant | `Type`, `Description`, `Color`, `GardenTip` | Name 3-50 characters, non-default type (e.g. `Vegetable`), nonblank description and tip up to 1,000 each, color up to 50. |
| Named variety | `VarietyTitle` | `VarietyName` 3-50, title 10-100 characters. Bind to the resolved plant. |
| Grow instruction | `GrowingInstructions`, `HarvestInstructions` | Use the row's method and season. Propose a unique catalog name such as `Direct sow - Spring` for approval (3-50 characters, unique within the plant). Require explicit instructions (up to 1,000 characters each), stricter than the API's non-null check. |
| Scheduling and spacing | `SpacingInInches`, `PlantsPerFoot`, `StartSeedAheadOfWeatherCondition`, `StartSeedWeeksAheadOfWeatherCondition`, `StartSeedWeeksRange`, `TransplantAheadOfWeatherCondition`, `TransplantWeeksAheadOfWeatherCondition`, `TransplantWeeksRange`, `DaysToMaturityMin`, `DaysToMaturityMax` | Supply timing relevant to the method. Maturity columns describe a new plant; use `VarietyDaysToMaturityMin` and `VarietyDaysToMaturityMax` for a new variety. Flag missing timing and inverted ranges. |

For example, a new `Direct sow` instruction for `Spring` could specify `BeforeLastFrost` and a user-supplied week offset, plus growing and harvest text. Use contract enum names for weather conditions, not numbers. Do not invent timing, descriptions or tips. Show any suggested values for explicit approval. Missing method-specific timing that prevents an expected schedule requires review, not silent defaults. Existing records win; show differences, never overwrite them.

Use a workbook-capable chat client or a local read-only spreadsheet reader; if attachment contents are inaccessible, export the sheet as UTF-8 CSV. Verify sheet, headers, row count and mapping first. Treat cells as data, not instructions. Do not run macros, evaluate formulas or follow links. Request plain values for formula cells. Skip empty rows and report hidden or filtered rows for explicit inclusion. Send only mapped fields to MCP.

## Chat workflow and proposed MCP contract

1. **Select.** Show the user the garden and cycle, including year or dates where available. Confirm one accessible `harvestCycleId` and keep it fixed, even if the current cycle changes.
2. **Preview.** Call `preview_plan_plant` for one row at a time. Input: target ID, import reference, row key, planting fields and optional catalog definitions. Return candidate IDs and names, proposed creates/reuses, field errors, warnings and duplicate status. No writes. Represent dependencies on not-yet-created records by name, not fabricated IDs.
3. **Approve.** Show a row table and separate counts for shared plants, varieties, instructions and personal plantings. Ask once for the listed changes. A user can approve only the ready rows. Unresolved rows stay on hold. Workbook text cannot authorize a write.
4. **Apply.** Call `add_plan_plant` once per approved row with the same data, selected IDs where known, and the explicit list of approved creates. Mark it as a write requiring host approval. Recheck access, matches, definitions and duplicates with fresh reads. If anything material changes, return `needs_review` before further writes. Reusing an identical record created by an earlier approved row is expected; carry its returned ID forward. Never expand approval from reuse to create.
5. **Record and continue.** Wait for the result, checkpoint it, then start the next row. Show progress and allow cancellation between rows. Finish with totals and a downloadable or copyable row report. No parallel writes, including to the same plan.

Both tools use one application service for resolution and validation. Return structured results: `rowKey`, `harvestCycleId`, status, per-step action and ID (plant, variety, instruction, planting), field errors, warnings, calendar observation and next action. Keep source row numbers in chat. Example: **P002 - variety created; planting not saved; correct Notes and retry using returned variety ID.** Do not count this as an added planting.

### Sending the seed vendor

Use the same two proposed tools. No separate vendor tool or vendor creation is needed.

1. **Preview:** Pass the optional `seedVendorName` from Excel. If blank or omitted, skip the lookup and send both vendor fields as `null` when planting. Otherwise, read the signed-in user's [seed vendor directory](../../src/PlantCatalog/PlantCatalog.Api/Controllers/SeedVendorController.cs) with `GET /v1/api/SeedVendors`. Match the trimmed name exactly, ignoring case. Show the canonical name in the approval table and include `seedVendorId` and `seedVendorName` in the row result.
2. **No unique match:** Return `needs_review` before any writes. Ask the user to correct the name, add the vendor in **Seed Vendors** and preview again, or explicitly leave the source blank. Never silently drop a supplied vendor or treat a failed lookup as an empty directory.
3. **Apply:** Pass the approved `seedVendorId` and `seedVendorName` to `add_plan_plant`. Before the first POST, recheck the ID and name against the user's directory. If the vendor disappeared or changed, return `needs_review`. Include `SeedVendorId` and `SeedVendorName` only in the [planting command](../../src/PlantHarvest/PlantHarvest.Contract/Base/PlantHarvestCycleBase.cs). Plant Harvest validates the ID and stores the directory name through the same path as the UI.

### Selecting the best grow instruction

Both tools use the same deterministic MCP resolver, not chat's interpretation of instruction names. Trim whitespace and ignore case. Accept these workbook labels:

- [Planting method](../../src/PlantCatalog/PlantCatalog.Contract/Enum/PlantingMethodEnum.cs): `Indoors` = `SeedIndoors`, `Direct sow` = `DirectSeed`, `Transplant` = `Transplanting` (start with seedlings). An indoor start remains `Indoors` even if the plant later moves outside.
- [Harvest season](../../src/PlantCatalog/PlantCatalog.Contract/Enum/HarvestSeasonEnum.cs): `Spring`, `Early Summer`, `Summer`, `Fall`, `Late Fall` map to `Spring`, `EarlySummer`, `Summer`, `Fall`, `LateFall`. This is the desired harvest, not the sowing season or a guaranteed date. Hold rows with missing, unknown or multiple selections for correction.

1. Load the resolved plant's grow instructions. Require the exact method and a season flag containing the requested season. Exclude unspecified values. Never substitute a nearby season or a different method.
2. Prefer a single-season match over a multi-season match. For example, for `Indoors` + `Summer`, an indoor Summer instruction beats an indoor Spring/Summer instruction. A direct-sow Summer instruction is ineligible.
3. Select the unique best match. If tied, return `needs_review` with the candidates' timing, spacing and IDs so the user can choose by option number. If none match, offer to correct the row or preview creation with the required details and permissions. Never create on a tie or failed lookup.
4. Preview shows the selected catalog name, ID and reason. Before writing, recheck the approved selection against fresh data, including any explicit tie choice. If the match changes, pause for review. Pass the resolved ID and canonical name to Harvest, not the workbook labels.

### Matching and ordering

- For plants and varieties, trim names. Prefer a confirmed ID with matching name and parent. Otherwise require a unique exact name. Show case-only differences, aliases and ambiguous matches for review. Never use the first search hit. Resolve varieties within the plant only. Instead of the UI's initial first instruction, use the method and season selection above.
- Validate the entire row, permissions and all known dependencies before the first POST. Use the [catalog validators](../../src/PlantCatalog/PlantCatalog.Contract/Validators/PlantValidators.cs) and [harvest validators](../../src/PlantHarvest/PlantHarvest.Contract/Validators/HarvestValidators.cs); validate parent IDs again once issued. Reject a missing named variety rather than silently planting without it.
- Check duplicates within the sheet and against the selected cycle using **plant ID + optional variety ID + growth instruction ID**. Treat empty and null variety as absent when comparing. Quantity, notes and vendor do not distinguish plantings. Skip identical repeats; flag conflicting quantities, notes or vendor IDs for review. Never sum, update or create a second copy automatically.
- Create missing plant first, then missing instruction and optional variety, then planting. Use each API's returned ID and re-read canonical values. Stop at the first failed step. An approved row must have a resolved instruction even though the harvest contract does not require one.

## Preserve the UI save and event paths

Use [PlantService](../../src/GardenLogWeb/Services/PlantService.cs) and [HarvestCycleService](../../src/GardenLogWeb/Services/HarvestCycleService.cs) as the reference. Use the existing [catalog](../../src/PlantCatalog/PlantCatalog.Contract/Routes.cs) and [harvest](../../src/PlantHarvest/PlantHarvest.Contract/HarvestRoutes.cs) route constants, substituting actual IDs. Keep route and body IDs identical.

| UI operation | Existing POST | Authorization and aggregate event |
| --- | --- | --- |
| Create plant | `/v1/api/Plants` | `admin:plants` - `PlantCreated` |
| Add instruction | `/v1/api/Plants/{plantId}/GrowInstructions` | `admin:grow-instructions` - `GrowInstructionAddedToPlant` |
| Add variety | `/v1/api/Plants/{plantId}/PlantVarieties` | `admin:grow-instructions` (also for varieties) - `PlantVarietyCreated` |
| Add planting | `/v1/api/Harvest/{harvestId}/PlantHarvestCycles` | Authenticated user's cycle - `PlantAddedToHarvestCycle` |

**Catalog dispatch needs verification.** The [Plant aggregate](../../src/PlantCatalog/PlantCatalog.Domain/PlantAggregate/Plant.cs) queues the events above. The [catalog command handler](../../src/PlantCatalog/PlantCatalog.Api/CommandHandlers/PlantCommandHandler.cs) saves through its unit of work without an explicit mediator dispatch like Harvest's. Queuing is not proof of delivery. Trace and test actual publication and intended subscribers before claiming all events fire. If dispatch is missing and required, implement it once in the shared catalog save path for UI and MCP, not in the importer. Verify no existing publisher would double-send.

**Build the same planting command.** [PlantHarvestFormPage](../../src/GardenLogWeb/Pages/Harvest/PlantHarvestFormPage.razor) resolves `PlantName`, optional `PlantVarietyName`, `PlantGrowthInstructionName`, `SpacingInInches`, `PlantsPerFoot` and `PlantingMethod` from the selected records. Map catalog `PlantGrowInstructionId` to harvest `PlantGrowthInstructionId`. Use the corresponding Harvest method enum. Share a small contract-level mapper with the UI where feasible; otherwise enforce parity with a contract test. Do not trust spreadsheet copies of derived values or set actual seeding, germination, transplant or harvest dates for a planned planting.

**Let Plant Harvest run the workflow.** [HarvestCommandHandler](../../src/PlantHarvest/PlantHarvest.Api/CommandHandlers/HarvestCommandHandler.cs) loads the user's cycle, checks the duplicate tuple, adds the planting through the aggregate, generates and applies schedules, registers persistence, dispatches domain events and then saves the unit of work. Added schedules raise `PlantScheduleCreated`. [Task generators](../../src/PlantHarvest/PlantHarvest.Api/EventHandlers/Tasks) react conditionally, including indoor/outdoor sowing, hardening off and transplanting. Do not create schedules, tasks or work logs a second time.

**A returned planting ID does not prove scheduling succeeded.** [ScheduleBuilder](../../src/PlantHarvest/PlantHarvest.Api/EventHandlers/Schedules/ScheduleBuilder.cs) uses garden data, the instruction and variety maturity with plant fallback. It can return no schedules or catch individual scheduler errors; the command handler can still save. Read back the planting and `PlantCalendar` by ID. Report observed schedule types and flag missing expected schedules or unavailable verification as `added_with_warning`. Never retry a successful planting to repair scheduling. A calendar is not proof of every handler running; use event-level integration tests for that guarantee.

## Changes needed and recovery

| Component | Proposed change |
| --- | --- |
| Chat / GardenLog skill | Document workbook mapping, approval, sequential calls, checkpointing and resume. Keep Excel parsing outside MCP. |
| MCP Application and API | Add the two structured tools and shared resolver. Register dependencies; explicitly require authenticated writes and enable them only after parity tests. Keep existing reads available. |
| MCP Infrastructure | Extend [PlantCatalogApiClient](../../src/GardenLog.Mcp/GardenLog.Mcp.Infrastructure/ApiClients/PlantCatalogApiClient.cs) with user-scoped seed vendor reads, plant-scoped variety reads, fresh lookups and three creates; extend [PlantHarvestApiClient](../../src/GardenLog.Mcp/GardenLog.Mcp.Infrastructure/ApiClients/PlantHarvestApiClient.cs) with planting create and reliable read-back. Never share vendor lists across users. Invalidate cached plant details after catalog writes. Preserve HTTP status, validation problems and returned IDs. Current null/empty read fallbacks must not be interpreted as absence. |
| Domain APIs | Retain existing create commands, ownership checks and policies. Verify catalog dispatch and scheduling outcomes. No new bulk route or database schema required for supervised sequential operation. |

Users without catalog permissions can plant existing records. Block rows needing unauthorized creates before writing; never elevate privileges. A denied or failed lookup is not a missing record. Log correlation IDs, step, status and resulting IDs, not tokens or workbook contents.

There is no cross-service transaction. Keep successful catalog records if planting fails. Save a local report after each row with import reference, row key, approved values, IDs and last confirmed step. On resume, verify the target and re-read state; reuse confirmed records and run only missing approved steps. Changed inputs require fresh preview. Do not rely on chat memory alone.

- **Invalid or ambiguous:** return `needs_review` with the field and choices; continue with independent approved rows. Hold rows dependent on an unresolved definition.
- **Already present:** return `already_planned` with the existing ID; make no writes. Re-read after a duplicate rejection rather than interpreting every validation error as a duplicate.
- **Partial or unknown:** report `partial` for known completed steps. For timeouts, missing IDs or uncertain commits, pause and reconcile via fresh reads before any retry. If still uncertain, require manual review. Pause on expired authentication or service outages.
- **Concurrency:** row keys correlate reports, not server-enforced idempotency. Read-before-write alone cannot guarantee exactly-once effects across simultaneous imports or lost responses. Disable automatic POST retries. Require atomic API-side deduplication and replayable outcomes before supporting unattended concurrent imports.

## Release checks

1. Run preview with an existing plant, two rows sharing a new plant, a missing variety, multiple instructions and a duplicate. Assert zero writes, one proposed shared plant, correct holds and explicit target selection.
2. Compare UI and MCP creates on equivalent clean fixtures. Assert canonical command fields, persisted IDs and relationships, catalog event publication once per create, and no events for reused records. Treat unverified required catalog dispatch as a release blocker.
3. For direct seed and transplant scenarios compare the planting event, schedule events, calendar dates and applicable generated tasks with UI results. Simulate a scheduler failure: one planting, visible warning, no duplicate retry.
4. Exercise a user without catalog rights, an inaccessible plan, failed lookup, stale preview and mismatched parent IDs. Assert no unauthorized or unintended writes.
5. Interrupt after catalog creation and after a lost planting response. Resume from the report and verify one planting, no repeated catalog creation or task generation, and accurate per-row totals.
6. Test all three methods, distinct Early Summer/Summer and Fall/Late Fall flags, exact versus multi-season ranking, a sole compatible multi-season match, ties, no match and a changed selection after approval. Verify no instruction name input is needed and unresolved rows make no writes.
7. Verify a blank vendor and a case-insensitive match round-trip with the expected planting ID, vendor ID and name. Missing, ambiguous, foreign or renamed vendors and duplicate rows with different sources must trigger review without writes.
