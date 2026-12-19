# CareLoop Africa

Closing the loop between the clinic, the community health worker and the patient, on any phone, in Kenya, South Africa and Nigeria. Built on OpenMRS 3, the open-source medical record behind KenyaEMR and Nigeria's NMRS. All data is synthetic.

[![ci](https://github.com/FionaMich/careloop-africa/actions/workflows/ci.yml/badge.svg)](https://github.com/FionaMich/careloop-africa/actions/workflows/ci.yml) [![demo video](https://img.shields.io/badge/demo-2026--12--16-A4472A)](https://github.com/FionaMich/careloop-africa/releases/tag/demo-2026-12-16) ![licence MIT](https://img.shields.io/badge/licence-MIT-1E2340)

## At a glance

| | |
| --- | --- |
| Problem | A community health promoter measures a blood pressure of 182/112 at home and refers the patient; the patient never arrives and nobody notices. A viral load of 12,000 copies comes back and sits unread until the next routine visit. A missed refill becomes a missed visit becomes a patient lost to follow-up, found weeks later when tracing is hardest. Each is a loop that opened and never closed. |
| What CareLoop Africa does | Watches OpenMRS 3 for abnormal results, referrals, missed visits and missed refills using rules clinicians own. Each becomes a loop with an owner, a reason, a deadline and an escalation path. Clinicians see every open loop inside the OpenMRS chart and on a facility worklist sorted by urgency. Community health workers get follow-up tasks in the shape their own app already uses. Patients get a discreet SMS, a USSD menu in their language, or an Android app built for cheap phones. Loops close with evidence, and a guarded AI note summarises them for the clinician who approves it. |
| Shape | Five C# microservices on .NET 10, each with its own PostgreSQL database, talking through versioned events with a transactional outbox and idempotent consumers; a YARP gateway in front; OpenMRS 3 read over FHIR R4 and never written; a React Native patient app; an OpenMRS 3 frontend module; three country packs on one codebase. |
| Runs on | Docker Compose on a laptop with no internet beyond pulling images (`make up`); Helm charts with a default-deny network policy per service for a cluster. No cloud is used, by design, until the residency questions in ADR 0002 are answered. |
| AI | Five uses of Claude through Anthropic's API, synthetic data only, US processing recorded in the residency register, each with a call card and a guard that checks the output before anyone sees it: the loop summary, a stall review of every escalated loop, a patient helper in ten languages answering only from a reviewed guide, a consult scribe that turns a nurse's dictation into a grounded FHIR note, and a discretion red team that reads every SMS template as a nosy stranger would. Every call is priced and recorded in `ai_events`; a daily budget stops the spend; the `/ai` ledger shows tokens, cost and latency per use. No model ever decides who is flagged or writes to a patient. |
| Proof | 81 automated tests across .NET, the app and the module, plus 44 AI guard tests and four live evaluations against the real model; 54 edge-case ids carried as test names, 115 edge-case tests green in each of the three countries; three country packs each passing the whole .NET suite (181 tests) and the same 45 contract tests in CI; a canary patient proving that no patient value reaches a log, event or URL; gitleaks on every push; CI green in 4 minutes 14 seconds with six container images built and scanned. |

Status: built on 16 December 2026 in one working day with Claude Code, following [AGENTS.md](AGENTS.md). "How this was built" below says what exists, with the numbers measured that day; [Future work](#future-work) says what was designed and not finished.

## See it move

Sixteen silent GIFs, each a real recording of the running stack on 18 December 2026 (synthetic data), framed by Remotion. Each runs one to two and a half minutes and loops. Made with `scripts/record.mjs`, which screencasts a scripted journey through the Chrome DevTools Protocol from a plan in `scripts/gif-plans/`, so every one can be remade after a change. Step 22 under "How this was built" describes each one and the tool it shows. A GIF over a few megabytes can take a moment to start on GitHub.

**Which country each GIF shows.** Every GIF was recorded on the Kenya pack (`MARKET=ke`), so the patient screens are in Kiswahili or English and the numbers are Kenyan. The journeys behind them are not Kenya-only: the server-side tests behind them (sign-in codes, device binding and remote wipe, the USSD menu and SMS replies, the loop rules that fill the worklist, the helper's danger path and the AI budget, the scribe's grounding guard, the care desk) run in CI for South Africa and Nigeria too and pass. The app's own lock and PIN tests are Jest tests that do not depend on the country, as the table under Testing shows. A recording per country would show the same screens in isiZulu or Yoruba; the stack runs one country at a time (`make up MARKET=za`), and on this laptop's disk a second full stack is a day's work, so those recordings are future work rather than claimed.

| The patient app | Lock, hide, Kiswahili, wipe |
| --- | --- |
| ![The patient app: sign in by SMS code, choose a PIN, mark a dose, enter a reading in range and then a red flag, see visits and every open loop](.github/readme/gifs/app-start.gif) | ![Lock, hide, wipe: the lock screen, a wrong PIN, the Privacy screen, every tab in Kiswahili, hide at once, then sign out and clear the phone](.github/readme/gifs/app-privacy.gif) |

![A basic phone: dial the USSD code, choose a day, confirm, ask for a call, reply by SMS, STOP, consent again, all in Kiswahili and naming no condition](.github/readme/gifs/ussd.gif)

**Where the USSD GIF comes from.** It is the built-in web phone simulator, not Africa's Talking. No Africa's Talking key has been set in this repository, so no message in any GIF or screenshot went through their API or reached a real phone. The simulator and the Africa's Talking callback end in the same handler, `MessagingApi.Ussd` in `services/messaging`. The simulator posts `sessionId`, `phoneNumber` and the menu path `text` as JSON to `POST /v1/ussd`. Africa's Talking posts the same three fields as a form to `POST /v1/gateway/africastalking/ussd?token=...`, which checks the token and calls that handler. Both get back `CON` or `END` text. The Africa's Talking side is proven by tests with a stubbed HTTP handler (step 17), not by a live call. To see it live, put a sandbox key in `.env` as described under "A real gateway, sandbox only" and dial the code in the Africa's Talking sandbox simulator.

![The facility worklist: every open loop with its reason, owner and clock, filtered by who should act, one closed with evidence, and the clinician rules behind every flag](.github/readme/gifs/worklist.gif)

![OpenMRS 3, the record itself: sign in, choose a location, find Wanjiku, read her chart with the 182/112 reading and the Open loops panel (red flag, owner, deadline, Close with evidence), then Vitals; the loops engine polls this over FHIR and never writes to it](.github/readme/gifs/openmrs.gif)

![RabbitMQ between the services: exchanges, bindings, an inbox per service and the dead-letter twins, then a burst of events from the phone simulator](.github/readme/gifs/rabbitmq.gif)

![CI on every push: GitHub Actions with build, tests on real containers, the edge-case table, gitleaks, images to the registry and the artifacts each run leaves](.github/readme/gifs/ci.gif)

![One command on a laptop: make up, make seed, the health and OpenAPI surfaces, the edge-case table and the app tests, typed back from real transcripts](.github/readme/gifs/terminal.gif)

![How one reading moves through the services: the repository's stack diagram lit hop by hop, from a blood pressure recorded in OpenMRS 3 through the integration poller, RabbitMQ, the loops rules, messaging, community, the patient app and Claude](.github/readme/gifs/architecture.gif)

![Docker, the stack as containers: the compose table, image sizes, the chiselled non-root Dockerfile, a failed exec because the image has no shell, health checks and live CPU and memory, from real transcripts](.github/readme/gifs/docker.gif)

| The patient helper | The consult scribe |
| --- | --- |
| ![The patient helper: a question in Kiswahili answered from the clinic's guide with citations, a chest-pain message that skips the model and shows the emergency numbers, and a request for a result that is refused](.github/readme/gifs/helper.gif) | ![The consult scribe: a nurse's dictated account becomes a structured note, every number checked against the source, flags from the Kenya thresholds, a FHIR bundle of preliminary observations](.github/readme/gifs/scribe.gif) |

![The AI ledger: every model call with tokens, cost and latency by use case and model, today against the daily cap and all time, the model roles and the rate table](.github/readme/gifs/ai-ledger.gif)

![The care desk: a health-day campaign drafted by one nurse, her own approval refused, a second person approving with a six-digit code sent by SMS so the campaign reaches the three patients who said yes, a KES 50 airtime thank-you approved the same way against the daily cap, a call-back dialled and ended, and an SMS reply naming a test refused by the deny list before a plain reply goes through](.github/readme/gifs/care.gif)

| Browser QA with Playwright | Playwright and Selenium |
| --- | --- |
| ![Playwright's HTML report from make test-web: 19 tests green, the drafter-refusal test opened with its steps, screenshot and video, then its trace with a snapshot before and after each action and the network tab filtered to the approval POST that came back 409](.github/readme/gifs/qa-report.gif) | ![A terminal typing back the real runs: 19 Playwright tests passed in 1.6 minutes, then 9 Selenium WebDriver tests passed on the same Chromium](.github/readme/gifs/qa-terminal.gif) |

## Engineering practices, and where to see each one

For a reviewer checking this repository against a senior .NET platform role: each practice, the code that does it, and the test, picture or record that proves it. Where something is designed but not running, the row says so.

| Practice | Where it lives | Proof |
| --- | --- | --- |
| C# and .NET distributed microservices | Five .NET 10 services and a YARP gateway, each service with its own PostgreSQL database and its own migrator and application logins ([Architecture](#architecture)) | 181 .NET tests per country in CI; the architecture GIF lights one reading hop by hop |
| Event-driven design | Wolverine on RabbitMQ: versioned integration events, a transactional outbox in each service, a durable inbox keyed by event id, one exchange per event and an inbox queue per service, dead-letter twins | the RabbitMQ GIF; `EC_SVC_03_every_integration_event_carries_its_short_name_as_message_identity` |
| Idempotency | The inbox makes a redelivery a no-op; the poller skips a FHIR version already seen; an airtime reward carries an idempotency key; every seed and loader run converges on the same state | `EC_MSG_001_the_same_event_delivered_twice_is_applied_once` in every service, against real RabbitMQ; `EC_MSG_016_..._even_when_the_event_arrives_twice`; `EC_AI_004_indexing_twice_leaves_one_point_per_passage...` |
| Out-of-order events and failure modes | An encounter closes a loop only if it is newer than the loop; each inbox is consumed in order and every event carries the patient as its partition key, ready for sharding by patient when one consumer is too slow; the poller keeps its cursor when OpenMRS fails; the summary still serves when the vector store or the model is down | `EC_LOOP_007_an_encounter_after_the_loop_opened_closes_it_but_an_older_one_does_not`; `EC_AI_005_with_qdrant_down_...`; `EC_OPS_003_with_no_model_...`; `EC_SVC_001_one_service_down_others_still_routed`; `EC_SVC_002_upstream_timeout_...` |
| Retries with limits | Wolverine retries then dead-letters; the seed and the Synthea loader retry a 5xx with backoff; the guideline index retries at start-up | the dead-letter alert; [issue #9](https://github.com/FionaMich/careloop-africa/issues/9) and its regression test |
| Kubernetes | A Helm chart per service in `deploy/charts/`: an Argo Rollouts canary (a plain Deployment when Rollouts is off), a default-deny `NetworkPolicy`, a `PodDisruptionBudget`, a KEDA `ScaledObject` that scales on request rate from Prometheus, a workload-identity `ServiceAccount`, secrets from the CSI secret store | every chart renders its seven resources with `helm template`; not yet deployed to a cluster |
| Azure | The charts are written for AKS (workload identity, Key Vault through the CSI driver); the messaging layer switches from RabbitMQ to Azure Service Bus topics with a managed identity when `ServiceBus:Namespace` is set ([`CareLoopService.cs`](services/shared/CareLoop.Platform/CareLoopService.cs)); the collector can export to Application Insights with one exporter | coded and designed, not run: no test exercises Service Bus yet, health data residency waits on ADR 0002, and Azure is a paid service that needs Fiona's approval first |
| Observability | OpenTelemetry traces, metrics and logs from every service; domain metrics; Prometheus with SLO recording rules and burn-rate alerts; Grafana Cloud export behind a saved token ([Observability](#observability-metrics-traces-slos-and-alerts)) | `EC_OPS_07_...` (no patient in a metric label); `EC_GOV_001_...` (no canary in a log) |
| Guardrails | SLOs in `ops/slos.yaml`; alerts with runbooks; gitleaks before commit and in CI; Trivy failing CI on any fixable CRITICAL or HIGH finding; images pushed only from a green `main`; the `e2e` workflow on those exact images | the CI GIF; [QA in the release process](#qa-in-the-release-process) |
| Testing as a discipline | Unit, integration on real containers, contract tests across three country packs, browser end to end with Playwright and Selenium, live AI evaluations; every edge case and every fixed bug carries its id in the test name | [Testing](#testing); the QA GIFs; `make test-edge`, `make test-regression` |
| AI tooling across the workflow | Built with Claude Code under [AGENTS.md](AGENTS.md): plan approval per phase, test first, a review before each commit, a learning note per section. In the product, five guarded model calls, each with a call card, an evaluation and a cost ledger | [AI: evals, tokens, cost, budget and runbooks](#ai-evals-tokens-cost-budget-and-runbooks); the AI ledger GIF |
| The Campfire Rule | Leave the code better than you found it, in its own commit. Loading 10,000 Synthea patients exposed three bugs nobody had asked about: the CIEL padding bug that kept glucose and viral load out of the seed ([#10](https://github.com/FionaMich/careloop-africa/issues/10)), OpenMRS flushing its search index on every write ([#11](https://github.com/FionaMich/careloop-africa/issues/11)) and glucose visits refused for a decimal ([#12](https://github.com/FionaMich/careloop-africa/issues/12)); a red CI run exposed a flaky metrics test that listened to other tests' threads (d72b16f); writing this section found the architecture table naming an event that does not exist (`ServiceRequested`, really `ReferralRecorded`); writing the microservices section found two more (`MessageRequested`, really `ContactRequested`, and a technology row citing gateway tests as outbox tests); waiting on a real loop in the end-to-end journey found the outbox that never sent most events ([#14](https://github.com/FionaMich/careloop-africa/issues/14)) and the CIEL cross-maps that hid every glucose ([#15](https://github.com/FionaMich/careloop-africa/issues/15)) | each fixed in its own commit with a test where one was possible |
| On-call as feedback | Every failure becomes an issue, a fix, a regression test and, when no test can guard it, an alert. The `e2e` workflow opened [issue #9](https://github.com/FionaMich/careloop-africa/issues/9) by itself; [issue #6](https://github.com/FionaMich/careloop-africa/issues/6) became the `InboxWithoutConsumer` alert; each alert links to a runbook | [Bugs: found, reproduced, tracked, fixed and guarded](#bugs-found-reproduced-tracked-fixed-and-guarded); [Runbooks](#runbooks) |
| Event sourcing | Not used. Each loop is stored as its current state plus an append-only list of steps (`LoopStep`: when, what, by), which the chart panel shows as its history. The current state is what the worklist sorts on 10,000 patients, and nothing here needs to replay or rebuild past states, so full event sourcing would add a projection to maintain with no reader for it | [`Loop.cs`](services/loops/src/CareLoop.Loops/Domain/Loop.cs) |

## Platforms and what CareLoop Africa builds on each

| Platform | What it is | What CareLoop Africa builds there | Why this one |
| --- | --- | --- | --- |
| OpenMRS 3 | The open-source electronic medical record used across African HIV programmes: KenyaEMR is a distribution of it, Nigeria's NMRS is built on it, and it runs in Rwanda, Mozambique, Uganda, Tanzania and parts of South Africa | A read-only client over its FHIR R4 API (Patient, Observation, Condition, MedicationRequest, Encounter, ServiceRequest), a poller that turns new records into small events, a read-only MCP server scoped by patient, and a frontend module that puts the "Open loops" panel in the chart and a worklist on the home page | A product that asks clinicians to leave their record system does not get used; OpenMRS is the record system |
| Community Health Toolkit (CHT) | The open-source platform behind Kenya's national eCHIS, used by community health promoters on their own phones | A fake CHT that follows the documented OpenMRS integration shape: a referral arrives as a CHT `data_record`, a follow-up task goes back as a task document, with a cap of eight tasks per promoter per day | The promoter stays in the app the Ministry gave them; the loop reaches them without a new app |
| SMS, USSD, voice and airtime (Africa's Talking) | The channels every phone in the three countries has, including feature phones with no data, through one Africa's Talking account for Kenya, South Africa and Nigeria | A fake gateway with a web phone simulator, approved templates in every pack language, consent and opt-out per channel, a USSD menu (next visit, choose a day, call me back), delivery receipts, and the care desk at `/care` (step 25): approval codes by SMS, campaigns to patients who opted in, airtime and data thanks for a loop closed with evidence, call-backs by voice and an SMS chat, each sent only after a person approves | A smartphone app alone would miss most of the patients who drop out of care; airtime is the one reward every phone can receive |
| Anthropic (Claude API) | Hosted Claude models | One summarising call behind a guard, with a call card, `inference_geo: "us"`, synthetic data only, logged to `ai_events` | One provider for laptop and demo; the residency consequence is written down in ADR 0003 instead of hidden |
| Qdrant | An open-source vector database, run in Docker Compose | One collection per market of the country's guideline passages, embedded at start-up; the loop summary retrieves the passage behind each loop and cites it | The summary should quote the rule that fired, not paraphrase it from memory; a vector store makes that retrieval, and the citation that follows, checkable |
| Voyage AI (optional) | Hosted text embeddings | `voyage-3.5` replaces the local hashed embedder when a key is set; the default needs no key and no network | The local embedder is enough for eight passages a market and keeps `make up` offline; the vendor is a switch, not a dependency |
| Expo (React Native) | Build toolchain for React Native | The patient app "Daily Notes": a discreet name and icon, PIN lock, SQLCipher store with the key in the Android Keystore, offline outbox, Today, Readings with a red-flag path, Visits, Loops, Privacy | One Android codebase for phones with 2 GB of memory and a 360 by 640 screen |
| GitHub | Source control, Actions, releases | The repository, CI (secret scan and forbidden-files guard, build and test with the edge-case table, patient app tests, six container images built and scanned by Trivy), the demo release with its video | A pushed commit is the only way anything reaches CI or a release |
| Docker | Containers | Every service as a multi-stage, chiselled, non-root image with a health probe; Compose runs OpenMRS 3 and the whole product on a laptop; Testcontainers starts real PostgreSQL and RabbitMQ for the integration tests | The same image runs in tests, locally and on a cluster |

No paid account was opened. The only key the stack can use is an Anthropic key in a git-ignored `.env`, and everything except the live summary works without it.

## OpenMRS, explained: the record we build on and never replace

**Why OpenMRS.** OpenMRS is an open-source medical record built for places where a clinic may have one server, an unreliable link and a large HIV programme. It began in 2004 as a collaboration between the Regenstrief Institute and Partners In Health, building on the AMPATH record system in Eldoret, Kenya. It is now the base of Kenya's KenyaEMR and Nigeria's NMRS, and it runs in Rwanda, Mozambique, Uganda, Tanzania and parts of South Africa (sources in `docs/research/sources.md`). A product that closes care loops in these countries has to work with the record clinicians already use. It cannot ask them to switch.

**How OpenMRS models care.** Four ideas carry almost everything, and each one shaped a decision here.

| Idea | What it is in OpenMRS | What it means for CareLoop Africa |
| --- | --- | --- |
| Patient and person | A person with names, a birth date, a sex and attributes; a patient is a person with identifiers. The identifier comes from the ID generation module (`idgen`), with a check digit | The Synthea loader asks `idgen` for each identifier rather than inventing one. That made issue #11 traceable: a retried POST was refused because the first attempt had already used its identifier, and the loader now looks the patient up by the identifier it sent |
| Encounter inside a visit | A clinical event at a location, of a type (Vitals, Consultation), with a provider and a date, grouped into a visit | Each Synthea visit becomes one Vitals encounter, so a nurse sees readings grouped the way she would have recorded them |
| Observation (obs) | One answer to one question: a concept, a value (numeric, coded, date or text) and a time, inside an encounter; obs can nest in groups | Every reading the loops engine acts on is an obs. A systolic and a diastolic are two separate obs, which is why the rules accept either half of a blood pressure |
| Concept dictionary | Every question and answer is a concept with a class, a datatype, units, numeric ranges and a precision rule, mapped to reference terms in CIEL, LOINC and SNOMED CT | The dictionary is the contract. CIEL 887 (glucose) allows no decimals, so OpenMRS refused every visit carrying 94.6 (issue #12). CIEL 887 also maps to LOINC 2345-7, serum glucose, not the 2339-0 our rules use, so we now read the CIEL code first (issue #15) |

**CIEL, the dictionary underneath.** The reference application ships the Columbia International eHealth Laboratory (CIEL) dictionary, the one most African OpenMRS sites use. Its concepts have stable numeric ids (5085 systolic, 5086 diastolic, 887 glucose, 856 HIV viral load, 5096 return visit date), and OpenMRS gives each a uuid made from the id padded with `A` to 36 characters. Issue #10 was a padding bug in our seed: a three-digit code came out 35 characters, so glucose and viral load were never seeded. Because CIEL also maps each concept to LOINC and SNOMED CT, one OpenMRS observation reaches us with four codings, and choosing the right one is a clinical decision, not a parsing detail.

**Three ways in, and the one we use.**

| Interface | What it is | Our use |
| --- | --- | --- |
| The database (MariaDB) | OpenMRS's own tables | Never. Its schema belongs to OpenMRS and changes between versions; a product that reads it breaks on upgrade and skips every privilege check |
| REST (`/ws/rest/v1`) | The native API, with custom representations such as `v=custom:(uuid,display)` that return only the fields asked for | Writing synthetic data (the seed and the Synthea loader), and the lookups the FHIR API does not offer, such as a patient by identifier |
| FHIR R4 (`/ws/fhir2/R4`, the FHIR2 module) | The standard surface: Patient, Observation, Encounter, ServiceRequest, MedicationRequest, Condition, with search by `_lastUpdated` | Everything the product reads, through `openmrs-integration` only, with a dedicated read-only user (ADR 0005) |

**OpenMRS 3, the frontend.** OpenMRS 3 (O3) is a set of microfrontends. Each module is an ES module loaded through an import map, and it adds screens by registering extensions into named slots on pages other modules own. A distribution such as KenyaEMR is mostly a choice of modules and configuration. This is what makes "no new app for staff" possible: our panel goes into the chart the nurse already has open.

**What we built on OpenMRS.**

| Piece | Where | What it does |
| --- | --- | --- |
| The Open loops module | `apps/o3-open-loops` | An O3 frontend module. `routes.json` declares the extension `open-loops-panel` in `patient-chart-summary-dashboard-slot`, so every open loop with its reason, owner and clock sits in the patient summary. It also declares a link in `homepage-dashboard-slot` and a page at `/open-loops` with the facility worklist. It is registered in the reference frontend's import map by `openmrs/frontend/register-module.py` and served from `dist/`; it requires `fhir2 >= 2.0.0` |
| The integration | `services/openmrs-integration` | Polls FHIR every 20 s by `_lastUpdated`, reads each changed resource back by id so an event carries the version OpenMRS holds now, skips versions it has seen, turns records into small events (`ObservationRecorded`, `EncounterRecorded`, `ReturnVisitScheduled`, `MedicationRequested`, `ReferralRecorded`, `PatientRegistered`, `PatientDeceased`) and publishes them through an outbox. It never writes to OpenMRS |
| The code mapping | `FhirMapper.cs` | Turns each observation's codings into the code the rules know, CIEL first, LOINC for other sources, and converts glucose from mg/dL to mmol/L. It is tested against observations recorded from this OpenMRS (`Recorded/`) |
| The OpenMRS MCP server | `OpenmrsMcpServer.cs` | Three read-only tools an agent can call: `openmrs_patient_summary` (sex, ten-year age band, deceased, last encounter; never a name or identifier), `openmrs_recent_observations` (the last 20 coded readings) and `openmrs_open_referrals`. Each is scoped to the patient in the caller's session, never to a patient id a model supplies |
| Synthetic data | `openmrs/seed.py`, `openmrs/synthea_load.py` | The named personas and canary records, then 10,000 Synthea patients with local names, through the REST API at low priority |
| The local OpenMRS | `docker-compose.yml` | The reference application 3.9 (backend, frontend, gateway and MariaDB), tuned for a laptop disk: search index writes that do not wait for a disk flush (issue #11) and Lucene commits every 30 s (issue #13) |

**What running it at scale taught us.** Loading thousands of patients into a real OpenMRS found six faults that a hand-made seed never would: #10 (the CIEL uuid padding), #11 (index flushes on every write), #12 (the dictionary's precision rule), #13 (a commit and fsync every second), #14 (an outbox that sent only its first batch, so most readings never reached the loops engine) and #15 (LOINC cross-maps that named a neighbouring test). Each one has an issue with the evidence, a fix and a test, in the bug table under Testing.

**What we deliberately did not build.** We do not write loop state back into OpenMRS, add a concept to its dictionary or change a form. The chart stays the legal record, and a clinician records care there as she always has. A future version could write a closed loop back as an encounter note through FHIR. That needs a write-capable user, a privilege review and the site's agreement, so it waits for a real deployment.

## Architecture

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/architecture/architecture-dark.png">
  <img alt="CareLoop Africa architecture. Three people on the left: a clinician inside OpenMRS 3, a community health promoter in the Community Health Toolkit, and a patient with either the Android app or a basic phone on SMS and USSD. The clinician's OpenMRS 3 frontend module, the patient app and the fake SMS and USSD gateway call the YARP gateway over HTTP; the gateway routes to five .NET 10 services, each with its own PostgreSQL database: openmrs-integration, loops, community, messaging and patient-api. openmrs-integration reads OpenMRS 3 over FHIR R4 and never writes to it. The services exchange events through RabbitMQ with a transactional outbox and an idempotent inbox. loops makes one guarded call to Claude through Anthropic's API for the clinician's summary. Every service sends telemetry through an OpenTelemetry collector with a patient-data scrubber in front of every sink." src=".github/readme/architecture/architecture-light.png">
</picture>

Drawn from what runs in `docker-compose.yml`, not from the plan. Events carry identifiers, codes, values and dates only. A service that needs a name asks OpenMRS through `openmrs-integration` with the patient's FHIR id, and only the OpenMRS chart ever shows it. Each event is partitioned by patient reference, so one patient's history stays in order while different patients are processed in parallel.

| Service | Owns | Reads | Publishes |
| --- | --- | --- | --- |
| `openmrs-integration` | The last-seen cursor per FHIR resource, recorded responses for tests, the read-only MCP server | OpenMRS 3 over FHIR R4 and REST, signed in with a session (ADR 0005) | `ObservationRecorded`, `EncounterRecorded`, `MedicationRequested`, `ReturnVisitScheduled`, `ReferralRecorded`, `PatientRegistered`, `PatientDeceased` |
| `loops` | The loop state machine (Pending, Open, Contacted, Scheduled, Escalated, Closed), clinician rules and thresholds, timers and escalation, the worklist, the summary guard and `ai_events` | Events from the other four services | `LoopOpened`, `LoopEscalated`, `LoopClosed`, `CommunityTaskRequested`, `ContactRequested` |
| `community` | Follow-up tasks, referrals, promoter assignments, the eight-a-day cap | The CHT webhook, `CommunityTaskRequested`, `LoopClosed` | `CommunityReferralReceived`, `CommunityTaskCompleted` |
| `messaging` | Consents per channel, encrypted phone numbers, approved templates, the USSD session, delivery receipts, the simulator | `ContactRequested`, the gateway webhooks | `MessageSent`, `PatientReplied`, `RescheduleChosen` |
| `patient-api` | Devices and sessions, the patient's own items (loops, visits, medicines), the client event log | `LoopOpened`, `LoopClosed`, `ReturnVisitScheduled`, `MedicationRequested` | `PatientReadingRecorded`, `PatientRescheduleRequested` |

## Microservices, one by one

Five .NET 10 services and a gateway. Each service owns one PostgreSQL database that no other service can read, and they talk only through events on RabbitMQ. The rule for drawing the boundaries was ownership: whoever has to answer for a piece of data owns its table. Loop state belongs to the loops engine, consent and phone numbers belong to messaging, and a device belongs to the patient API. The table sizes are from the running stack on 19 December 2026.

![Live transcripts from the running laptop: the integration's cursors, each service's own database, its RabbitMQ inbox and dead-letter queue, its outbox draining to zero, and the domain metrics in Prometheus](.github/readme/gifs/microservices.gif)

| Service | Its job | Tables it owns | HTTP surface (behind the gateway) | Consumes | Publishes | Size |
| --- | --- | --- | --- | --- | --- | --- |
| `openmrs-integration` | The only door to OpenMRS: polls FHIR in passes of at most 500 changes per type, each committed on its own (#17), reads each change back by id, maps codes, raises a referral only for FHIR's referral category (#18), publishes events; serves the read-only MCP server | `cursors`, `seen`, `patients`, `observations`, `referrals` | `/v1/status` (cursor per resource type), `/v1/poll`, `/v1/patients/{ref}/summary`, `/observations`, `/referrals` | nothing (OpenMRS is polled) | `ObservationRecorded`, `EncounterRecorded`, `ReturnVisitScheduled`, `MedicationRequested`, `ReferralRecorded`, `PatientRegistered`, `PatientDeceased` | 636 lines of C# |
| `loops` | The domain core: rules, the loop state machine, timers and escalation, the worklist, the AI summary, helper, scribe and stall review behind their guards | `loops`, `expectations`, `pending_closures`, `rules`, `summaries`, `ai_events`, `stall_reviews` | `/worklist`, `/v1/worklist`, `/v1/loops/{id}`, `/v1/loops/{id}/close`, `/v1/rules`, `/v1/clock/tick`, `/v1/patients/{ref}/summary`, the `/ai`, `/helper` and `/scribe` pages | 13 handlers: every OpenMRS event, community referrals and completed tasks, patient readings, replies and reschedules, contact attempts | `LoopOpened`, `LoopEscalated`, `LoopClosed`, `CommunityTaskRequested`, `ContactRequested` | 3,124 |
| `community` | The bridge to community health promoters in the CHT's shape: referrals in, follow-up tasks out, eight a day per promoter | `tasks`, `referrals`, `assignments` | `/v1/cht/reports` (the CHT webhook), `/v1/cht/tasks`, `/v1/cht/tasks/{id}/complete`, `/v1/patients/{ref}/chp` | `CommunityTaskRequested`, `LoopClosed` | `CommunityReferralReceived`, `CommunityTaskCompleted` | 265 |
| `messaging` | Every message to a patient: consent per channel, encrypted phone numbers, approved templates per language, the USSD menu, delivery receipts, the care desk with its two-person approvals, airtime and call-backs | `consents`, `messages`, `gateway`, `ussd_sessions`, `campaigns`, `rewards`, `calls`, `chats`, `approval_codes`, `data_protection_keys` | `/v1/ussd`, `/v1/sms`, `/v1/voice`, `/v1/gateway/inbound`, `/v1/gateway/receipts`, `/v1/consents/{ref}`, `/care`, `/simulator` and 30 more | `ContactRequested`, `PatientDeceased`, `LoopClosed` | `MessageSent`, `PatientReplied`, `RescheduleChosen` | 1,847 |
| `patient-api` | The patient app's back end: sign-in by SMS code, device binding, sync of the patient's own items, revocation and remote wipe | `devices`, `sign_in_codes`, `items`, `client_events` | `/v1/auth/start`, `/v1/auth/verify`, `/v1/sync`, `/v1/me/devices`, `/v1/me/sign-out`, `/v1/patients/{ref}/revoke` | `LoopOpened`, `LoopClosed`, `ReturnVisitScheduled`, `MedicationRequested` | `PatientReadingRecorded`, `PatientRescheduleRequested` | 435 |
| `gateway` (YARP) | The one front door: routes `/loops`, `/messaging`, `/community`, `/patient-api` and `/openmrs-integration`, rate limit of 300 a minute per client, body cap, security headers, timeouts per route | none | everything above | | | |

**What every service shares.** The shared library `services/shared/CareLoop.Platform` gives each service the same skeleton, so a fix lands in all of them at once.

| Pattern | How | Why it matters here | Proven by |
| --- | --- | --- | --- |
| Transactional outbox | Wolverine writes the event into the service's own database in the same transaction as the change that caused it, then sends it | A loop can never open without its `LoopOpened`, and a crash between the two cannot lose one | `PollPassTests` (issue #14), the outbox tests in each service |
| Idempotent inbox | Every handler first claims the event id in `processed_events`; a second delivery is a no-op | RabbitMQ delivers at least once, and an outbox may resend after a crash | `EC_MSG_001` in every service |
| Order per patient | Each event's partition key is the patient reference, and each inbox is consumed sequentially | Patient by patient, a closure never overtakes the opening; a closure that arrives first is held and applied when the loop opens | `EC-LOOP-02` in `LoopRulesTests` |
| Retries, then a dead-letter queue | Three retries with cooldown (100 ms, 500 ms, 2 s), then `careloop.<service>.dead-letter` | A poison message stops in plain sight instead of blocking the queue | issue #5 was found in a dead-letter queue |
| Database per service, two logins | A migrator login owns the schema; the application login can read and write rows but cannot change the schema | A bug or an injection in one service cannot reach another service's data or alter its schema | the integration tests connect as the application login |
| Health | `/health/live` for the process, `/health/ready` for its database and broker | Kubernetes restarts a dead process but only stops sending traffic to one that lost its database | `Reports_ready_when_its_database_and_broker_are_reachable` in every service |
| Telemetry | OpenTelemetry traces, metrics and logs to the collector, with a scrubber that redacts patient data before export | One trace follows a reading across every hop, and no log line carries a name or a phone number | `EC_GOV_001` canary test in every service |
| Images and deployment | Multi-stage, chiselled, non-root images; a Helm chart per service with a canary rollout, a PodDisruptionBudget, a NetworkPolicy and KEDA autoscaling on request rate | Services ship, scale and roll back independently | `helm template` renders seven kinds per chart |

**The life of one reading.** A nurse records 182/112 in OpenMRS. Within 20 s `openmrs-integration` lists it, reads it back by id, maps CIEL 5085 to the systolic code and commits `ObservationRecorded` with its cursor in one transaction. The outbox sends it to the `careloop.openmrs-integration` exchange, and RabbitMQ copies it into `loops.inbox`. The loops engine claims the event id, evaluates the rule (a red flag at 180 systolic or 110 diastolic in the Kenya pack, from the Kenya CVD guidelines), opens a loop owned by the clinician with a one-hour first-contact clock, and publishes `LoopOpened` and `ContactRequested`. The patient API puts the loop on the patient's phone, and messaging checks consent and sends a neutral SMS from an approved template in the patient's language. If nobody acts within a day, the loop escalates to the promoter: `LoopEscalated` and `CommunityTaskRequested`, and community queues a task in the CHT. When the patient answers through USSD, `RescheduleChosen` flows back and the loop moves to Scheduled. No service called another directly, and any of them can be down for a while: its events wait in its queue.

**What can go wrong between them, and what catches it.** Issue #14 is the honest example. The integration's outbox flushed once per resource type, and after the first flush Wolverine only stored events. Thousands of observations sat in the outbox table, never sent, while every health check stayed green. The scripted end-to-end journey caught it when it waited for a viral load loop that never opened. The follow-up is a gauge of unsent outbox envelopes per service with an alert, because a stuck outbox should page someone before a journey test has to find it.

## Why each technology

| Choice | Why |
| --- | --- |
| OpenMRS 3 rather than OpenEMR | OpenMRS is what the three countries already run in HIV care; the search for African OpenEMR deployments found none (ADR 0001). The FHIR2 module gives a standard R4 surface; its database is never a dependency. |
| A local hashed embedder before a vendor | Retrieval over eight passages a market does not need a hosted model to pick the right one; a deterministic bag of hashed words (1024 slots, stop words removed) ranks the right passage first for every seeded loop and survives a restart. Voyage is one environment variable away when the corpus grows. |
| Qdrant over its REST API, no client package | Three endpoints (create collection, upsert, search) are the whole surface used; a stable UUID per passage makes every re-index an update (EC-AI-04). |
| Session sign-in to OpenMRS rather than SMART on FHIR | The SMART-on-FHIR module for OpenMRS 3 is not maintained to a level a product can depend on; the REST session with a dedicated read-only user is (ADR 0005, research item R-02). |
| .NET 10 minimal APIs, EF Core, Npgsql | Each service reads in one sitting; one migrator login and one application login per database, and the application login cannot change the schema. |
| One PostgreSQL database per service | Ownership, not hardware: a service cannot read another's tables, so boundaries hold under deadline pressure. One server, five databases. |
| Wolverine with RabbitMQ | The outbox writes the event in the same transaction as the row that caused it, and the inbox keyed by event id makes a redelivery a no-op. Both are tested: `EC_MSG_001` delivers the same event twice and checks it is applied once, and `PollPassTests` checks that every event a poll pass writes leaves the outbox (issue #14). |
| YARP gateway | One front door for the rate limit, the body cap, security headers, timeouts per route and the authorization policy that becomes JWT validation with one setting. |
| Country packs as JSON (`markets/<code>/pack.json`) | A new country is a file: languages, templates, deny list, emergency numbers, phone and id rules, timers from the national guideline with its source, thresholds, consent wording. A test fails the build if a country value appears in the core (`EC_MKT_04`), and all three packs pass the same 40 contract tests (ADR 0004). |
| Claude through Anthropic's API | One summarising call, masked inputs, grounding and advice filters, clinician approval, `inference_geo: "us"`; the residency consequence is in ADR 0003. Rules decide every flag; the model never decides who is flagged and never writes to a patient. |
| React Native with Expo, SQLCipher, Keystore | Patients share phones and lose signal: the app has a neutral name, a PIN, an encrypted store, an offline outbox with a written conflict rule per table, and a wipe on sign-out or revocation. |
| SMS and USSD as first-class channels | Every patient step works on a feature phone. The app is the richer channel, never the only one. |
| Design tokens shared by the app and the OpenMRS module | "Clay and ink": one palette file checked by a WCAG AA contrast test, so the panel in the chart and the app on the phone look like one product. |

## Security and networking

The threat model, the trust boundaries, the network layout and the eight things a real deployment must change are in [SECURITY.md](SECURITY.md). The short version:

- **One front door.** Only the gateway (port 8080) and OpenMRS (8090) listen on every interface, so a phone on the same Wi-Fi can reach them. The five services, PostgreSQL, RabbitMQ and its console are bound to `127.0.0.1` in Compose. In a cluster each chart renders a `NetworkPolicy` that denies everything, then allows HTTP in from the gateway and out to PostgreSQL, RabbitMQ, the OpenTelemetry collector and DNS.
- **Services talk through events, not to each other.** The one service-to-service HTTP call is patient-api asking messaging to send a sign-in code.
- **Phone numbers live in two services only**, encrypted with ASP.NET Data Protection and looked up through a peppered HMAC. They are never in an event, a log or a URL. Device tokens are 256-bit random values stored as HMAC-SHA256; sign-in codes are hashed, five attempts, ten minutes; `auth/start` answers 202 whether or not the number exists.
- **Discreet by default, proven by tests.** No template in any of the six languages names a condition, a medicine, a clinic type or a result (`EC_MSG_001`, run per pack); the push notification says only "You have an update" (`EC_APP_010`); the deny list in each pack holds the words that must never appear (`HIV`, `VVU`, `ART`, `CCC`, `viral`, `CD4`, `TB` and their translations).
- **Images come from CI, not from a laptop.** Only an image that passed the Trivy scan on `main` is pushed to `ghcr.io/fionamich/careloop-africa/<service>`, tagged `:main` and `:sha-<commit>`, with the workflow's own token (`packages: write` on that job only). `make up-from-registry` pulls those.
- **Images and charts.** Chiselled Ubuntu base with no shell, non-root, read-only root filesystem, dropped capabilities, resource limits, a pod disruption budget, a workload identity per service account, secrets from a secret store through the CSI driver. Trivy fails CI on any CRITICAL or HIGH finding with a fix.
- **Secrets.** gitleaks runs in pre-commit and in CI, a forbidden-files check refuses a tracked `.env` or key, and the example env file holds empty values. The history has been scanned: five commits, 1.46 MB, no leaks.

### Setting a token through a script

A token pasted into a chat stays in that transcript. Typed as a command argument, it lands in the shell history and in `ps` for anyone on the machine. Saved in a tracked file, it is one `git add` from being public. So every token this project needs reaches the laptop through a small script that Fiona runs in her own terminal. [`scripts/set-grafana-token.sh`](scripts/set-grafana-token.sh) is the pattern:

1. **Hidden input.** `read -rsp` asks for the token without echoing it. It is never a command argument, so it is not in the history or the process list.
2. **Checked before it is saved.** The endpoint must look like `https://otlp-gateway-prod-<region>.grafana.net/otlp`, the instance ID must be a number and the token must start `glc_`. A wrong paste fails at once instead of producing a collector that silently exports nothing.
3. **Saved where git cannot take it.** The values go into `.env`, which is git-ignored, created with mode `600` (only Fiona's user can read it). Old `GRAFANA_OTLP_` lines are removed first, so running it again replaces the token instead of adding a second one.
4. **Used only when present.** Compose adds the Grafana overlay with `${GRAFANA_OTLP_TOKEN:+--config=/etc/otelcol/grafana.yaml}`. With no token the collector runs its local configuration and nothing leaves the laptop.
5. **One container restarted.** Only the collector is recreated, because it is the only thing that reads these values.
6. **Guards behind it.** gitleaks in pre-commit and CI, and the forbidden-files check that refuses a tracked `.env`, catch the case where a token ends up in a file anyway.

To check it worked without ever looking at the token, run `docker inspect careloop-africa-otel-collector-1 --format '{{join .Args " "}}'`. It should list both `config.yaml` and `grafana.yaml`, and `docker compose logs otel-collector` should show no export errors. In Grafana, Explore on the Prometheus data source should then show `target_info` for each `service_name`. On 19 December, `count by (service_name) (target_info{deployment_environment="local-demo"})` returned all five services a few minutes after the collector restarted. To rotate, create a new token on the stack's OpenTelemetry page, run the script again, then delete the old token in Grafana.

If the restart seems to hang (it did on 19 December, when the integration's catch-up kept the disk at 86% IO pressure), check `cat /proc/pressure/io` and wait. Do not start a second `docker compose up` for the collector: Docker is still creating the new container under a temporary name, so a second run fails with a name conflict and changes nothing.

## Standards: FHIR R4, the clinical codes and the community shape

CareLoop Africa invents no record format. It reads the medical record in HL7 FHIR R4, the international standard for exchanging health records as typed resources over REST, and it names every reading by the code OpenMRS already gives it.

**Reading OpenMRS over FHIR R4.** `openmrs-integration` is the only service that talks to OpenMRS, through the FHIR2 module at `/openmrs/ws/fhir2/R4/` ([`OpenmrsClient.cs`](services/openmrs-integration/src/CareLoop.OpenmrsIntegration/Infrastructure/OpenmrsClient.cs)). It never writes there.

| FHIR resource | What CareLoop Africa takes from it | Event it publishes |
| --- | --- | --- |
| `Patient` | the FHIR id, the community id, whether deceased (names stay in OpenMRS) | `PatientRegistered`, `PatientDeceased` |
| `Observation` | the code, the value, the unit and the time of blood pressure (systolic and diastolic as components), glucose, viral load and the return-visit date | `ObservationRecorded`, `ReturnVisitScheduled` |
| `Encounter` | the patient and the time, which closes a loop as seen when it is newer than the loop | `EncounterRecorded` |
| `ServiceRequest` | an active referral and its reason code | `ReferralRecorded` |
| `MedicationRequest` | the date the supply runs out, never the medicine's name | `MedicationRequested` |

**How the poll works** ([`Poller.cs`](services/openmrs-integration/src/CareLoop.OpenmrsIntegration/Infrastructure/Poller.cs)):

1. For each type, ask for everything changed since the cursor: `Observation?_lastUpdated=ge2026-12-19T05:00:00Z&_sort=_lastUpdated&_count=100`, oldest first, following the bundle's `next` links. OpenMRS writes those links with its own host name, so only the query part is kept and sent to our own base address.
2. Read each listed resource back by id, so the event carries the version OpenMRS holds now, not the one the search listed.
3. Skip a resource whose `meta.versionId` was already seen (the `seen` table), so a re-listed record publishes nothing.
4. Write the events through the outbox and move the cursor in the same transaction. If OpenMRS is down or answers 5xx, the cursor stays where it was and the next pass resumes from the same point.

**The codes.** A reading is matched by its LOINC code. OpenMRS 3's demo dictionary often carries only the CIEL concept, so [`FhirMapper.cs`](services/openmrs-integration/src/CareLoop.OpenmrsIntegration/Infrastructure/FhirMapper.cs) maps CIEL to LOINC as well.

| Reading | LOINC | CIEL | Rule it feeds |
| --- | --- | --- | --- |
| Systolic blood pressure | 8480-6 | 5085 | blood pressure red flag and high band |
| Diastolic blood pressure | 8462-4 | 5086 | the same |
| Blood pressure panel | 85354-9 | | groups the two |
| Glucose, mg/dL | 2339-0 | 887 | high glucose |
| HIV-1 viral load, copies/mL | 25836-8 | 856 | high viral load |
| Return visit date | | 5096 | missed visit |

A CIEL concept's uuid is its code padded with `A` to 36 characters (`887AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA`). The seed got this wrong for three-digit codes until [issue #10](https://github.com/FionaMich/careloop-africa/issues/10), and the regression test now checks every code it uses. Synthea's conditions arrive as SNOMED CT: hypertension 59621000, type 2 diabetes 44054006, HIV 86406008. The loader turns them into the readings above. Country thresholds and timers sit next to each code in `markets/<code>/pack.json`, each with the guideline it came from.

**What CareLoop Africa writes in FHIR.** One thing. The consult scribe turns a nurse's dictation into a FHIR `Bundle` of type `transaction` holding one `Observation` per vital sign, with status `preliminary` and its LOINC code (`EC_AI_011_the_fhir_bundle_has_one_preliminary_observation_per_vital_with_its_loinc_code`). The nurse reviews it. CareLoop Africa never posts it to OpenMRS.

**The community side.** A referral from a community health promoter arrives as a Community Health Toolkit `data_record`, the shape the CHT documents for its OpenMRS integration (`form`, `fields`, `reported_date`, `contact`), parsed down to ids, codes and the reading ([`CommunityApi.cs`](services/community/src/CareLoop.Community/Api/CommunityApi.cs), `A_cht_referral_report_parses_with_ids_codes_and_the_reading_only`). A follow-up goes back to the promoter as a CHT task document.

**The other standards in use.**

| Standard | Where |
| --- | --- |
| Model Context Protocol | The read-only OpenMRS MCP server: `openmrs_patient_summary` (sex, ten-year age band, never a name), `openmrs_recent_observations` (LOINC code, value, unit, date) and `openmrs_open_referrals`, each scoped to the patient in the caller's session |
| OpenAPI 3 | Every service serves its own document (`Serves_its_OpenAPI_document` in each service's tests) |
| OpenTelemetry (OTLP) and W3C trace context | Traces, metrics and logs from every service to the collector; one trace follows a request across the gateway and the bus |
| Prometheus exposition format | The collector serves every service's metrics at `:8889`; RabbitMQ serves its own at `:15692/metrics/per-object` |
| E.164 | Every phone number, stored only in `messaging` and `patient-api`, encrypted |
| BCP 47 language tags | Template languages in each pack (Kenya `sw`, `en`; South Africa `zu`, `en`, `xh`, `af`, `st`; Nigeria `en`, `ha`, `yo`, `pcm`, `ig`) |

## Testing

| Command | What it proves |
| --- | --- |
| `make test` | Unit tests, and integration tests against real PostgreSQL and RabbitMQ started by Testcontainers: health, OpenAPI, the canary scrubber and the duplicate-event inbox in every service, plus each service's own rules. |
| `make test-edge` | Every edge case by id. A test named `EC_LOOP_005_...` carries the trait `Category=EdgeCase`; CI writes the table to the job summary and fails if any id is red. |
| `make test MARKET=za` | The whole suite for another country, including the same 45 pack contract tests against another country: languages present for every template, no deny-list word in any rendered message, one SMS segment per reminder (GSM-7 or UCS-2 counted correctly, Yoruba tone marks included), valid emergency numbers, phone rules that produce E.164, timers with a source. |
| `make test-mcp` | The OpenMRS MCP server: tool schemas, the patient scope from the gateway header, refusals, no personal data in any response. |
| `make eval` | The summary guard over the 14-line golden set: every advising, ungrounded, double-cited or injected line dropped, every grounded line kept. |
| `make test-mobile` | The patient app's ten Jest tests: red-flag bands, the offline outbox, PIN lock and wipe after ten wrong tries, server-wins merge, no forbidden word in any string. |
| `make test-o3` | The OpenMRS 3 module's logic: worklist order, deadline wording, loop descriptions by rule and value, no close as Seen or Transferred without evidence (`EC_LOOP_03`), URL encoding. |
| `make test-web` | Browser QA against the running stack: 19 Playwright tests, then 9 Selenium WebDriver tests on the same Chromium. Every web page renders a full screen with a clean console, no staff page shows a phone number, the worklist filters add up, the care desk refuses a drafter's own approval and a reply that names a test, the USSD menu names no condition, a danger sign skips the model, and the gateway refuses a burst with 429. Needs `make up && make seed`; `make test-e2e` runs it too. |
| `make test-regression` | Every test that guards a bug already fixed: .NET tests with the trait `Regression`, then Playwright `@regression` and Selenium `-m regression` when the stack is up. See "The regression suite" below. |
| `make seed-synthea` | A Synthea population with local names, loaded into OpenMRS through its REST API at low priority. See "Synthetic patients at scale". |
| `make test-all` | All of the above, as CI runs it. `make chaos`, `make load` and `make test-contract` print that they are not built and exit cleanly rather than claim tests that do not exist. |

**Every country, every push.** CI runs the whole .NET suite three times, once per country pack, as three parallel jobs, and the container images are published only when all three pass. Run 50326564791 (commit 0aa17e9, 18 December 2026):

| Country | Languages tested | .NET tests | Edge-case tests | Pack contract tests | Strict discretion red team |
| --- | --- | --- | --- | --- | --- |
| Kenya (`ke`) | Kiswahili, English | 181 passed, 4 skipped | 115 of 115 | 45 of 45 | Opus 176 reads, Sonnet 160 reads, 0 leaks |
| South Africa (`za`) | isiZulu, English, isiXhosa, Afrikaans, Sesotho | 181 passed, 4 skipped | 115 of 115 | 45 of 45 | Opus 440, Sonnet 400, 0 leaks |
| Nigeria (`ng`) | English, Hausa, Yoruba, Nigerian Pidgin, Igbo | 181 passed, 4 skipped | 115 of 115 | 45 of 45 | Opus 440 with 0 leaks; Sonnet 400 with 1 read flagged for review (see the red team section) |

The four skipped tests are the live AI evaluations, which run only with a key (`make eval-live`). Adding South Africa and Nigeria to CI found two tests that still built Kenyan phone numbers, which the other packs rightly refuse; both now make a number in the current pack's format. The care desk (step 25), the USSD menu, consent, sign-in codes, device binding and the loop rules are all inside the suite each country runs.

Rules that keep the tests trustworthy: fakes for every outside system (recorded OpenMRS responses, a fake CHT, a fake gateway, a scripted model), frozen clocks, fixed seeds, named personas shared by tests and demos, property-based tests for the rules (FsCheck), and test names that state the behaviour ("an impossible reading is a data error, never an emergency").

The personas: **Wanjiku** (Nyeri, 182/112 measured at home by her promoter, basic phone shared with her grandson), **Otieno** (viral load 12,000 and a missed return visit), **Baraka** (no phone and no consent, so nothing may be sent), **Thandiwe** (Soweto, 134/86, isiZulu), **Funmilayo** (Ibadan, glucose 14.2 mmol/L, Yoruba) and the canary **Zzyzx-Test** (199/119) whose values exist only so a test can prove they never reach a log, a trace, a queue message or a URL.

![Terminal: the thirteen loop rule tests pass, then the market pack contract tests pass with 40 of 40 for MARKET=ke, 40 of 40 for za and 40 of 40 for ng, run on 16 December 2026](.github/readme/04-loops-engine/loop-rules-and-market-packs.jpg)

![Terminal: the patient app's Jest run with 5 suites and 10 tests passed, then tsc --noEmit with no type errors](.github/readme/09-mobile-app/jest-and-tsc.jpg)

![Terminal: the OpenMRS 3 module's five logic tests pass under node --test, then the design-token contrast test passes all seven WCAG AA checks](.github/readme/07-o3-open-loops-panel/o3-and-token-tests.jpg)

### Browser QA: Playwright and Selenium

The .NET suites prove each service's rules. These two suites prove what a nurse and a patient actually see, in a real browser, through the real gateway, against the running stack with seeded synthetic data. Both are in `tests/`, both run with `make test-web`, and both drive Chromium 160 (Playwright its headless shell, Selenium the full browser through chromedriver), so a difference between them is almost always a difference in the tool.

| Suite | Where | Tests | What it adds |
| --- | --- | --- | --- |
| Playwright Test 1.66, TypeScript | `tests/web/specs/` | 19 in 7 files | Web-first assertions that wait on their own, and a trace, a video and a screenshot of every test in an HTML report. Proves the journeys: the care desk, the helper, the phone simulator, the worklist filters and the gateway's limit |
| Selenium WebDriver 4.38, Python and pytest | `tests/selenium/` | 9 | The W3C WebDriver standard, the protocol a Selenium Grid or a cloud device farm speaks, so the same tests can later run on other browsers. Reads the browser's own console log, and types with the keyboard as a person would |

What the Playwright tests prove, by file:

| File | Tests | The behaviour |
| --- | --- | --- |
| `pages.spec.ts` | 9 | `/worklist`, `/care`, `/simulator`, `/helper`, `/scribe` and `/ai` each render more than 80 words of synthetic data with no script error and no failed request in the console. `/worklist`, `/care` and `/ai` never show a number in E.164 form |
| `care.spec.ts` | 3 | The nurse who drafted a campaign is refused when she approves it (must-refuse), then her draft is rejected so the desk is left clean. A chat reply naming a viral load test is stopped by the deny list and never joins the thread; a plain reply goes through. The delivery log has exactly the columns When, Patient, Template, Language, Status and Provider, and no number or condition word in it |
| `worklist.spec.ts` | 4 | Each owner filter shows only patients with a loop that owner holds, and the loop rows left on screen equal the count on its chip. The late filter shows only loops past their first-contact deadline |
| `simulator.spec.ts` | 1 | A basic phone dials the USSD code, chooses 1, and neither screen names a condition, a medicine or a result, nor shows a blank date (issue #1) |
| `helper.spec.ts` | 1 | A chest-pain message comes back as an emergency answered by `rules`, not by a model, and the emergency card shows. No credit is spent |
| `z-rate-limit.spec.ts` | 1 | 400 requests at once from one address: some come back 429 because the limit is 300 a minute, none come back anything else, and `/health/live` still answers. It runs last because it spends the address's minute |

The Selenium tests repeat the six page checks through WebDriver's console log, and three journeys with the keyboard: the USSD menu to the next visit with no condition named, the Nurse filter hiding every card without a nurse loop, and a danger sign typed and sent with Enter.

**What the suites found on their first runs.**

1. **A 404 on every load of the care desk and the phone simulator.** Selenium's console check failed where Playwright's page-error check had passed: both pages first called `/v1/...` at the root, which the gateway does not route, and only then retried under `/messaging`. The pages now try the gateway path first (commit f9664cb), and Playwright's page check now fails on console errors too, so the two tools agree.
2. **The gateway's limit is tight for a real clinic.** The gateway allows 100 requests a minute from one address. One care desk tab left open polls six endpoints every five seconds, 72 requests a minute, and every click adds seven more. Two nurses behind one clinic router would already see 429s. The limit is a security control, so the suites paced themselves under it until Fiona decided: on 19 December she raised it to 300 a minute per client (commit 8d1e9a3, issue #2). A limit per signed-in person replaces it when staff sign-in lands.
3. **Two of my own test assumptions were wrong.** The worklist's Community chip counts loops (286), while the filter leaves one card per patient (35), so the first version of the filter test compared loops with cards. And the first Selenium USSD test was named "in Kiswahili", but it never checked the language, and its screenshot showed the reply in English, because that synthetic phone's consent language is English. It is now named for what it proves.
4. **The USSD next-visit reply read "Your next visit: -."** when no visit was booked (`Menu.cs`), as the Selenium screenshot below shows. A new sentence would have needed twelve translations and a speaker's review, so the fix reuses wording that is already approved: with no visit booked, "My next visit" opens the day picker (commit 12f9336, issue #1, edge case EC-MSG-24). The test was written first and failed in all three countries.

**What runs where.** The browser suites need the whole stack up, OpenMRS included. They run on the laptop with `make test-web`, and in GitHub Actions in the `e2e` workflow after every green `ci` run on `main` and every night (see "QA in the release process" below). CI runs the .NET suites for all three countries on every push. The two browser runs above were on the Kenya pack, on 18 December 2026: Playwright 19 of 19 in 1.6 minutes, Selenium 9 of 9. Both reports stay local (`tests/web/playwright-report/`, `tests/selenium/results/`), and `npx playwright show-report` opens the HTML one.

![Playwright's HTML report: 19 passed, 0 failed, grouped by file, each test with its time, its video and a View Trace link](.github/readme/26-qa/playwright-report.jpg)

![One Playwright test opened: the twelve steps of the drafter-refusal test with each locator and time, the final screenshot of the care desk with the rejected draft, the trace and the video](.github/readme/26-qa/playwright-test.jpg)

![The Playwright trace viewer on the same test: the action list on the left, a film strip of the page along the top, the DOM snapshot of the care desk at the moment the test checks the campaigns table, and the call details below](.github/readme/26-qa/playwright-trace.jpg)

| Selenium: the USSD menu | Selenium: the Nurse filter | Selenium: a danger sign |
| --- | --- | --- |
| ![Selenium's final screenshot of the phone simulator: the USSD screen reads "Your next visit: -." for a phone with no visit booked, before the fix in issue #1](.github/readme/26-qa/selenium-ussd.jpg) | ![Selenium's final screenshot of the worklist with the Nurse filter on: one patient card, a missed return visit owned by the nurse after escalation from the promoter](.github/readme/26-qa/selenium-worklist-nurse.jpg) | ![Selenium's final screenshot of the patient helper: a chest-pain message typed in English, answered at once with the emergency number 999 and a Kiswahili emergency message, because Kiswahili is the selected language](.github/readme/26-qa/selenium-helper-danger.jpg) |

### The QA practice, mapped to a QA automation role

Each line of a typical QA and test automation brief, where it lives in this repository, and the evidence a reviewer can open.

| Practice | Where | Evidence |
| --- | --- | --- |
| Automated tests for the critical workflows | 132 .NET test methods in seven projects, 19 Playwright and 9 Selenium tests, the scripted journey `scripts/e2e.sh`, 13 Jest and 9 module tests, 3 Maestro app flows, 2 seed tests | Every critical workflow (a reading opens a loop, a referral arrives, a discreet SMS goes out, USSD reschedules, a loop closes with evidence, the app syncs offline) is covered at two layers or more: see the coverage table below |
| Functional, integration, regression and end-to-end testing | Functional: the rules per service. Integration: Testcontainers starts real PostgreSQL and RabbitMQ. Regression: `make test-regression`. End to end: `make test-e2e` and the `e2e` workflow | The test pyramid below, with counts |
| Identify, reproduce, document and track bugs | GitHub Issues with a bug form (`.github/ISSUE_TEMPLATE/bug.yml`): severity, found by, steps from `make up && make seed`, expected, actual, evidence, regression test | [Issues #1 to #9](https://github.com/FionaMich/careloop-africa/issues?q=is%3Aissue), every one with its root cause and fix commit |
| Validate fixes and keep them fixed | A bug is closed only with a test that failed before the fix and passes after it, tagged `Regression` (.NET), `@regression` (Playwright) or `regression` (pytest) | The red and green runs for issue #1 and issue #9 below |
| Testing in the development and release process | Pre-commit gitleaks; `ci` on every push and pull request for three countries; container images published only after every suite and a Trivy scan pass; the `e2e` workflow after every green `ci` on `main` | The pipeline table below |
| Monitor automated tests and investigate failures | The `e2e` workflow runs nightly as well, writes one summary table with flaky tests, keeps traces for 14 days and opens or comments on an `e2e-failure` issue by itself | Issue #9, opened by the first run, triaged and fixed the same morning |

**Critical workflows and the layers that test them.**

| Workflow | Unit and rules | Integration (real PostgreSQL and RabbitMQ) | Edge cases by id | Browser (Playwright, Selenium) | Scripted journey |
| --- | --- | --- | --- | --- | --- |
| A high reading opens a loop with an owner and a deadline | `LoopRulesTests` | `PlatformTests` (outbox, idempotent inbox) | EC-LOOP-01 to 09, EC-SVC-01 to 03 | worklist filters | yes |
| A community referral arrives and comes back closed | community service tests | yes | EC-SVC-03 (a referral from community opens a loop in loops) | worklist | yes |
| A discreet SMS goes out, in the patient's language, only with consent | `MenuAndDiscretionTests`, pack contract tests ×3 countries | `CareDeskTests` | EC-MSG-01 to 24 | care desk deny list, simulator | yes, with the canary scan |
| USSD: next visit, another day, call me back | `Menu.Answer` tests | `CareDeskTests` | EC-MSG-04, 23, 24 | simulator (both tools) | yes |
| A loop closes only with evidence and proposes one reward | domain tests | `EC_MSG_016` through the bus | EC-LOOP-03, EC-MSG-16 | | |
| The AI summary is grounded and approved, a danger sign skips the model | `AiGuardTests`, golden set | | EC-AI-01 to 12 | helper danger path | |
| The patient app locks, wipes and syncs offline | Jest | `DeviceBindingTests` | EC-APP-01 to 11 | | Maestro |
| The gateway refuses floods and keeps health checks open | `GatewayTests` | | | `z-rate-limit.spec.ts` | |

**The test pyramid.**

| Layer | Count | Runs | Time |
| --- | --- | --- | --- |
| Unit and rules (.NET, Jest, node) | about 110 methods, more cases once theories run per country | every push, three countries in parallel | seconds |
| Integration with Testcontainers | about 30 methods across the five services and the gateway | every push | about 2 minutes a country |
| Edge cases by id | 77 tagged methods, reported as a table in the job summary | every push, per country | inside the above |
| Regression | 16 .NET methods (one runs per country and language; six guard the actionable window from issue #23, four the replay from #24), 8 Playwright, 7 Selenium, 2 Python | every push (.NET, Python) and every e2e run (browser) | inside the above |
| Browser end to end | 19 Playwright, 9 Selenium, the 8-step scripted journey | after every green `ci` on `main`, nightly, and on the laptop | about 3 minutes once the stack is up |
| Live AI evaluation | 4, skipped without a key | `make eval-live` by hand | minutes, spends credit |

### Bugs: found, reproduced, tracked, fixed and guarded

Every bug the suites or the live stack found is a closed GitHub issue that a stranger can follow: how to reproduce it from `make up && make seed`, what should happen, what happened, the root cause, the commit that fixed it, and the test that guards it.

| Issue | Severity | Found by | What was wrong | Class | Fix | Guarded by |
| --- | --- | --- | --- | --- | --- | --- |
| [#1](https://github.com/FionaMich/careloop-africa/issues/1) | S3 | live stack, then both browser suites | USSD "Your next visit: -." with no visit booked | product | 12f9336 | `EC_MSG_024_...` per country and language; `simulator.spec.ts` |
| [#2](https://github.com/FionaMich/careloop-africa/issues/2) | S2 | Playwright | gateway limit of 100 a minute blocks two nurses on one network | product | 8d1e9a3 | `z-rate-limit.spec.ts` |
| [#3](https://github.com/FionaMich/careloop-africa/issues/3) | S3 | Selenium | a 404 in the console on every care desk load | product | f9664cb | `pages.spec.ts`; Selenium page tests |
| [#4](https://github.com/FionaMich/careloop-africa/issues/4) | S2 | live stack | USSD answered 500 on a phone two patients share | product | 7c37787 | `EC_MSG_023_...` |
| [#5](https://github.com/FionaMich/careloop-africa/issues/5) | S2 | live stack, dead-letter queue | Wolverine could not build the `LoopClosed` handler, so no rewards | product | da2f7b9 | `EC_MSG_016_...` through the bus |
| [#6](https://github.com/FionaMich/careloop-africa/issues/6) | | live stack | a stray second consumer on `messaging.inbox` | environment | process stopped | the `InboxWithoutConsumer` alert |
| [#7](https://github.com/FionaMich/careloop-africa/issues/7) | S4 | CI country matrix | two tests built Kenyan numbers that the other packs refuse | test | 0aa17e9 | `EC_APP_005_...`, `EC_APP_006_...` in za and ng |
| [#8](https://github.com/FionaMich/careloop-africa/issues/8) | S3 | live AI evaluation | the red team's reader was cut at 300 tokens and failed for the wrong reason | test harness | b8eb1d7 | `EC_AI_012_...` (fails closed) |
| [#9](https://github.com/FionaMich/careloop-africa/issues/9) | S3 | the `e2e` workflow, by itself | the seed crashed on the HTML page OpenMRS serves while it starts | harness and workflow | 2600b82 | `openmrs/test_seed.py` in `ci` |
| [#10](https://github.com/FionaMich/careloop-africa/issues/10) | S2 | the Synthea loader's live test | glucose and viral load were never seeded: a CIEL uuid for a three-digit code came out 35 characters and 404ed, and a comment blamed the dictionary | product (seed) | 2b5ff63 | `CielTests` in `openmrs/test_seed.py` |
| [#11](https://github.com/FionaMich/careloop-africa/issues/11) | S2 | the first bulk Synthea load | 2 patients a minute, and 66 of the first 100 left in OpenMRS with no readings: OpenMRS flushed its search index to disk on every write, a patient POST outlived the 60-second timeout, and the retry was refused because the first attempt had saved the patient | environment and loader | e0b3819 | `IdempotentPatientTests` in `openmrs/test_synthea_load.py` |
| [#12](https://github.com/FionaMich/careloop-africa/issues/12) | S2 | the worklist and loop metrics staying flat during the bulk load | every visit with a glucose reading was refused (a decimal on CIEL 887, which allows none) and the loader never read the encounter answer, so it counted the patient as loaded | loader | b0e843e | `WholeNumberReadingTests`, `EncounterFailureTests`, `RepairTests` |
| [#13](https://github.com/FionaMich/careloop-africa/issues/13) | S3 | the bulk load slowing to 11 to 17 patients a minute | Lucene committed, and fsynced, every second; the requests' index refresh queued behind it on a rotational laptop disk. A stop between checkpoints also left loaded patients out of the loader's state file | environment and loader | fb49d80 | `StopMidRunTests` in `openmrs/test_synthea_load.py` |
| [#14](https://github.com/FionaMich/careloop-africa/issues/14) | S1 | the scripted journey, waiting for a viral load loop that never opened | the integration flushed its outbox once per resource type, and after the first flush Wolverine only stored events: 7,971 observations and encounters were never sent while every health check stayed green | product | c73a4d1 | `PollPassTests` (real Postgres and RabbitMQ, an in-memory OpenMRS) |
| [#15](https://github.com/FionaMich/careloop-africa/issues/15) | S1 | tracing #14, grouping the integration's observations by code | glucose and diastolic readings reached the rules as LOINC 2345-7 and 35094-2, the CIEL cross-maps, so none ever opened a loop | product | c73a4d1 | `FhirMapperTests` against observations recorded from the local OpenMRS |
| [#16](https://github.com/FionaMich/careloop-africa/issues/16) | S2 | the scripted journey, once its Scheduled step was made strict | on a phone two patients share, a day chosen by USSD went to the newest consent's own last loop, which was already closed, instead of the loop of the last message the phone received. The step had passed without checking anything since it was written, because `cmd && ok` never fails under `set -e`. The first red run was void: the test's probe class did not end in `Handler`, so Wolverine never registered it | product, then test | d9ddbfa, a5b25ae | `EC_MSG_025_...`; the strict step in `scripts/e2e.sh` |
| [#17](https://github.com/FionaMich/careloop-africa/issues/17) | S2 | `/v1/status` frozen for 45 minutes during the bulk load | one poll pass read the whole backlog, up to 50 pages per type one resource at a time, and committed once at the end: a catch-up after a facility outage could run for an hour and a failure lost all of it | product | 6115d37 | `PollPassTests` with an in-memory OpenMRS that pages like the real one |
| [#18](https://github.com/FionaMich/careloop-africa/issues/18) | S1 | 285 referral loops opened in one hour, all for blood tests | every active ServiceRequest became a community referral, but OpenMRS's FHIR2 builds ServiceRequest only from lab orders, so promoters got a follow-up task for each serum calcium | product | 9dd8718 | `FhirMapperTests` against a lab order recorded from the local OpenMRS |
| [#19](https://github.com/FionaMich/careloop-africa/issues/19) | S2 | correcting the 285 loops of #18 | any loop closed with evidence proposed an airtime reward, so a loop closed as `Died` put one for the deceased patient's phone on the care desk | product | 091bf9f | `EC_MSG_026_...` for Died, Duplicate, Declined and DataErrorResolved |
| [#20](https://github.com/FionaMich/careloop-africa/issues/20) | S1 | the Observation cursor still frozen after #17 was deployed | a fixed 30 s timeout against a first catch-up page that took OpenMRS 34 s under load: every pass failed, so the cursor could never move and the backlog only grew. The status called it "unreachable" | product | 876573e | `OpenmrsClientTests` with an OpenMRS that answers late |
| [#21](https://github.com/FionaMich/careloop-africa/issues/21) | S2 | reading the chart panel after #15 let glucose readings reach the rules | a glucose under 3.9 or over 20 mmol/L opened a `RedFlagBp` loop, so 64 hypoglycaemia loops showed as "Blood pressure: red flag" in the chart and were counted as blood pressure in Prometheus. After deploy, the 231 loops and 230 community tasks already stored were relabelled from their reason code (ids kept, so it can be reversed); counters already scraped keep the old label | product | c075e10 | `LoopRulesTests.A_red_flag_glucose_is_its_own_loop_type_...`, a timer for every loop type in every pack, and the panel's `describe` |
| [#22](https://github.com/FionaMich/careloop-africa/issues/22) | S3 | re-recording the worklist GIF with 9,824 Synthea patients | every date on the worklist left out the year, so a catch-up loop for a reading from 20 Dec 2025 read "opened 20 Dec" and "Escalates Sun" on 19 Dec 2026, as if tomorrow | product | c9b5b3b, f63649e | `WorklistDatesTests` |
| [#23](https://github.com/FionaMich/careloop-africa/issues/23) | S2 | the worklist after the Synthea load: 4,506 of 4,643 open loops were past their deadline | the first read of a patient's history opened a loop for every abnormal reading however old, and one loop per reading, so the emergency list held hypoglycaemia from December 2025. Each reading timer now has an actionable window (red flags 14 days, raised readings and data errors 90, viral load 180, [ADR 0007](docs/adr/0007-actionable-window-and-one-loop-per-problem.pdf), clinician lead to confirm); a later reading of the same type joins the open loop; `POST /v1/loops/reconcile` closed 3,850 stale loops as `OutsideWindow` and 237 duplicates, cancelling 1,537 community tasks, leaving 574 open | product | 1154779, a380a52, 801ad19 | `ActionableWindowTests`, the pack contract test |
| [#24](https://github.com/FionaMich/careloop-africa/issues/24) | S3 | 4,353 observations stored under LOINC 2345-7 and 35094-2 that no rule had read | they were stored before the CIEL mapping fix (#15), so the rules never saw them, and the glucose values were still in mg/dL. `POST /v1/observations/replay` reads each again from OpenMRS, maps it through today's mapper and publishes it once; the stored row is corrected, so a second replay publishes nothing. The 1,138 inside 90 days were replayed: 84 loops opened (77 raised blood pressure, 2 red-flag blood pressure, 5 low glucose), 43 readings joined open loops, the rest were normal or too old | product | 40d3b35, 032f482 | `ReplayTests` |

**One bug end to end: issue #1.** The live stack showed the dash; the Selenium screenshot above kept the evidence. The test came first, `EC_MSG_024_with_no_visit_booked_my_next_visit_offers_days_instead_of_a_dash_in_every_language`, and it runs once per country over every language of the pack. Against the old code it failed in all three countries with `ng en ends the session with nothing to do`. The fix is two lines in `Menu.cs` and reuses the approved day-picker wording, so no translation needed review. The same test then passed with the other nine menu tests, the Playwright and Selenium USSD tests gained an assertion that the screen never shows `: -`, and the issue was closed with links to both. The GIF below replays it.

### How I solved the errors that kept coming back

Most bugs in the table above died in one commit. A few came back, or hid behind each other, for hours. These are the ones that taught me the most, and the method I used on each.

**The method, every time.** I never fix what I cannot see fail. For each persistent error I first wrote a test that reproduces it. Where I could, I pushed it alone, checked in CI that it failed *for the reason I expected*, then pushed the fix as its own commit and watched the same test turn green (#17, #19, #20 and #21 went this way). Where the fix had to land at once, as with #14, the test landed with it. When a red run failed for the wrong reason I called it void, said so in the bug row, and ran it again properly. Each failure gets a class before it gets a fix: product bug, test bug, environment, or flake. I never rerun a red job just to make it go green.

#### The end-to-end journey: one red workflow, six different causes

The `e2e` workflow starts the whole stack on a GitHub runner from the images CI built, seeds the personas, runs the scripted journey ([`scripts/e2e.sh`](scripts/e2e.sh)), then Playwright and Selenium. When it fails it comments on [issue #9](https://github.com/FionaMich/careloop-africa/issues/9). It was red from its first run on 19 December, and the red kept changing shape. Peeling it back one cause at a time:

1. **The seed crashed before anything ran.** OpenMRS answers with an HTML "starting" page for several minutes after its container is up, and the seed parsed it as JSON. I reproduced the exact `JSONDecodeError` in a unit test, made the seed wait for a real answer, and made the readiness check ask for a session instead of trusting the port (2600b82).
2. **My own secret scanner then failed CI.** The readiness check logged in with the demo password, and gitleaks flagged it. I rewrote the check to ask for OpenMRS's anonymous session, so no credential lives in the workflow at all, and recorded the old fingerprint instead of rewriting history (7ec53e1).
3. **"No test results found", three runs in a row.** The browsers never started, because the scripted journey failed first. The first cause: it timed out waiting for a viral-load loop. Every health check was green. Following one observation through each service, I found the integration's outbox flushed once per resource type, and after its first flush Wolverine only stored events: 7,971 observations and encounters had never been sent ([#14](https://github.com/FionaMich/careloop-africa/issues/14)). Grouping what it did send by code showed a second bug under the first: glucose and diastolic readings carried LOINC cross-map codes the rules did not know ([#15](https://github.com/FionaMich/careloop-africa/issues/15)). One commit, two regression suites (c73a4d1).
4. **A step that had never checked anything.** With loops flowing again, I read every step of the journey and found that the "patient reschedules" step was written as `cmd && ok`, which never fails under `set -e`. It had passed since the day I wrote it. Making it strict exposed a real product bug: on a phone two patients share, a day chosen by USSD went to a loop that was already closed ([#16](https://github.com/FionaMich/careloop-africa/issues/16), d9ddbfa). My first red test for it was itself void, because its probe class did not end in `Handler` and Wolverine never registered it; I renamed it, and the test then failed and passed for the right reasons (a5b25ae).
5. **Two browser tests, red three runs in a row.** Now the journey passed and Playwright ran: 17 of 19 green. I downloaded the evidence artifact and read Playwright's page snapshot for each failure instead of guessing. Both were test bugs. The worklist filter test counted a row as "Clinician" if the word appeared anywhere in it, and the new timeline says "Escalated from Clinician to Community". I gave each row a `data-owner` attribute and counted those. The care desk test assumed an SMS conversation existed, which is true on my laptop after days of demos and false on a fresh runner; it now sends its own inbound SMS first (88ed911).
6. **Green.** The run after those fixes (8f56b50) passed every journey step, all 19 Playwright tests and all 9 Selenium tests, and only then did I close #9.

The lesson I keep: an end-to-end failure is a stack of causes, and each fix only reveals the next. I fixed them in the order the run reached them and wrote a test for each layer, so none of them can come back silently.

#### The integration that stopped moving

During the 10,000-patient Synthea load the integration's cursor froze. My first fix ([#17](https://github.com/FionaMich/careloop-africa/issues/17)) capped each poll pass and committed it on its own, which was right but not enough: the cursor stayed frozen after deploy. Two fixes sharing one assumption, that OpenMRS answers fast, had failed, so I tested the assumption directly. With OpenMRS at 95% CPU the first catch-up page took 34 seconds against a fixed 30-second timeout, so every pass failed and the status called it "unreachable" ([#20](https://github.com/FionaMich/careloop-africa/issues/20)). The timeout is now configuration (120 seconds by default), and a timeout is reported as a timeout (876573e).

#### The bulk load that slowed to a crawl

The first Synthea load ran at 2 patients a minute. Instead of adding threads, I took three thread dumps of OpenMRS: every request was waiting on its search index flushing to disk after each write, and `iostat` showed 816 ms per write on this laptop's shingled drive. One local setting took a patient POST from over 60 seconds to 0.14 seconds ([#11](https://github.com/FionaMich/careloop-africa/issues/11), [#13](https://github.com/FionaMich/careloop-africa/issues/13)). The loader became idempotent at the same time, because a POST that times out may still have been saved.

#### The flaky test I fixed without reproducing it

`StopMidRunTests` failed once in CI with no state file at all. Sixty local runs on two Python versions never reproduced it. Rather than mark it flaky, I read the traceback: only a stop delivered while the worker pool was shutting down could skip the save. I moved the save into a nested `finally` and made it atomic with a temporary file and a rename (dec545b). It has passed in every CI run that reached it since.

#### The same mistake twice, so I wrote it down

Wolverine finds a handler class only if its name ends in `Handler` or `Consumer`. It cost me a broken reward flow ([#5](https://github.com/FionaMich/careloop-africa/issues/5)) and later a void red test (#16). The same library also names its metrics meter per service, so a plain `AddMeter("Wolverine")` silently exported nothing; I found that while adding an outbox alert (db3fede). The meter fix carries a one-line comment saying why, because a framework convention that fails silently is a bug waiting for the next person.

### The regression suite

`make test-regression` runs every test that guards a bug already fixed, across the three tools, so a release can be checked against the project's own history in a few minutes:

```bash
make test-regression          # .NET (trait Regression), then Playwright --grep @regression and pytest -m regression when the stack is up
```

The tag is part of the definition of done for a bug: the issue form asks for the regression test by name, and a bug is not closed without one. Prevention that is not a test is named as such (issue #6 is guarded by an alert, not a test).

### QA in the release process

| Stage | Runs | What blocks |
| --- | --- | --- |
| Pre-commit | gitleaks, the commit-message hook | a secret, a forbidden file |
| `ci`, every push and pull request | guards (gitleaks, forbidden files); the patient app (tsc, Jest); the OpenMRS 3 module build; the .NET build and every test for Kenya, then again for South Africa and Nigeria in parallel; the edge-case table; the design-token contrast test; the seed tests | any red test in any country |
| `ci`, images | six images built and scanned by Trivy; pushed to GHCR only from `main` and only after every test job passed | a CRITICAL or HIGH finding with a fix |
| `e2e`, after every green `ci` on `main`, nightly at 05:00 Nairobi time, and by hand | the whole stack started from those scanned images, seeded, then `scripts/e2e.sh`, Playwright and Selenium; one summary table; traces, videos, screenshots and service logs kept 14 days | a failed journey opens or updates the `e2e-failure` issue |

A test that passes only on its retry in CI is reported as **flaky**, not green (Playwright `retries: 1` when `CI` is set, counted by `tests/web/scripts/summary.mjs`). A flaky test is treated as a bug in the test or the product, never re-run until it passes.

### Monitoring the tests and triaging failures

When a run fails, the first question is which kind of failure it is, because each has a different owner and a different fix.

| Class | How to tell | Real example here |
| --- | --- | --- |
| Product bug | the same steps fail by hand; the trace shows the product doing the wrong thing | #1, #3, #4, #5 |
| Test bug | the product is right and the assertion or the data is wrong | #7, #8; the Selenium test named "in Kiswahili" that never checked the language |
| Harness or workflow bug | the failure is in setup, seeding or the pipeline, before any assertion runs | #9 |
| Environment | the failure moves with the machine, not the commit; the same commit is green elsewhere | #6; the 19 December Testcontainers timeouts below |
| Flake | passes on retry or alone, fails beside other tests | `EC_OPS_07`: green locally, red in CI on 7ec53e1 because the loop meter is static and loops opened by tests running in parallel reached its listener; it now listens only to its own thread (d72b16f) |

**Issue #9, the monitor working.** The first `e2e` run after the workflow was added failed and opened issue #9 by itself. The job summary showed the seed step red and every browser step skipped. The log showed a `JSONDecodeError` in `seed.py`: OpenMRS answers 200 with an HTML page while it is still starting, the readiness check had accepted any 200, and the seed parsed the page as JSON. A second, separate failure was the workflow's own: Selenium ran after its setup had been skipped and failed with `uv: command not found`. The regression test (`openmrs/test_seed.py`) serves that HTML page from a local server and was red against the old seed with the same error; the seed now reads it as not ready and keeps waiting, the readiness check asks for an authenticated session, and Selenium runs only when Playwright ran. The triage is written on the issue, and it closes when the next run is green.

**An environment failure, investigated rather than retried.** On 19 December, after a reboot, four Testcontainers tests failed locally in setup with `HttpRequestException` from Docker's create-container call. The inner exception was a timeout, the load average was 17 with 65% of CPU time waiting on the disk, and seventeen containers were starting at once. The same four tests passed in CI on the same commit. Classified as environment: nothing in the product changed, and the fix was to stop the other project's containers so one stack ran at a time.

## Observability: metrics, traces, SLOs and alerts

A nurse does not file a ticket when the worklist is slow. She stops opening it. So the stack has to say when it is unhealthy before anyone has to complain, and it has to say so without ever carrying a patient into a metric, a label, a log or a trace.

**The pipeline.**

```
5 services + gateway --OTLP--> OpenTelemetry collector --:8889--> Prometheus (:9090) --> recording rules --> alerts
   (traces, metrics, logs;        (batch; Prometheus exporter        ^                        (ops/slos.yaml)
    PatientDataScrubber on         with service_name label)          |
    every log record)                    |                RabbitMQ :15692/metrics/per-object
                                         +--(only when a token is saved)--> Grafana Cloud (OTLP over HTTPS)
```

- **Traces.** Every service runs the OpenTelemetry SDK for ASP.NET Core, HttpClient and Wolverine ([`CareLoopService.cs`](services/shared/CareLoop.Platform/CareLoopService.cs)). The W3C `traceparent` header follows a request from the gateway into a service and across RabbitMQ, so one trace shows a reading arriving, a loop opening and a message being proposed.
- **Logs.** Structured logs over OTLP. A `PatientDataScrubber` processor runs on every log record before any exporter. `EC_GOV_001_a_canary_value_written_through_ILogger_never_reaches_the_log_sink` writes a canary patient's values through `ILogger` and proves none reaches the sink, once per service.
- **Metrics.** ASP.NET Core's request histogram (`http_server_request_duration_seconds`), .NET runtime metrics, Wolverine's own meters, and the domain meters below. The collector ([`infra/otel/collector.yaml`](infra/otel/collector.yaml)) serves them all on `:8889`, and Prometheus ([`infra/prometheus/prometheus.yml`](infra/prometheus/prometheus.yml)) scrapes that and RabbitMQ's per-queue endpoint every 15 seconds.

**Domain metrics: what the product is doing, not only whether it is up.**

| Metric | Type | Labels | Recorded when |
| --- | --- | --- | --- |
| `careloop_loops_opened_total` | counter | `type`, `market` | a rule opens a loop |
| `careloop_loops_first_contact_hours` | histogram (1, 4, 12, 24, 48, 72, 168 h) | `type`, `market` | a loop moves from Open to Contacted: hours from the record in OpenMRS to the first attempt |
| `careloop_loops_escalated_total` | counter | `type`, `market`, `to` | a timer passes and the loop goes to the next owner |
| `careloop_loops_closed_total` | counter | `type`, `market`, `reason` | a loop closes, with its reason (`Seen`, `Transferred`, `Died`, `DataErrorResolved`, `Declined`, `Duplicate`, `OutsideWindow`) |
| `careloop_loops_outside_window_total` | counter | `type`, `market` | a reading is older than its actionable window on first read, so it opens no loop ([issue #23](https://github.com/FionaMich/careloop-africa/issues/23)) |
| `careloop_messages_total` | counter | `outcome` (sent, refused), `template`, `market` | a message is sent or refused by consent or discretion |

Labels are a closed list: loop type, country, owner role, close reason, template id. Never a patient reference, a reading, a phone number or a free-text reason, because a label is stored forever and shown to anyone with dashboard access. `EC_OPS_07_a_loop_through_its_whole_life_reports_counts_and_hours_but_never_a_patient_or_a_reading` drives a canary loop (`KE-CANARY-777`, 182/112) through its whole life and fails if `CANARY` or `182` reaches any label. Code lives in [`LoopMetrics.cs`](services/loops/src/CareLoop.Loops/Domain/LoopMetrics.cs).

**Service level objectives** ([`ops/slos.yaml`](ops/slos.yaml), 28-day windows):

| SLO | Objective | Measured as | Why this number |
| --- | --- | --- | --- |
| Gateway availability | 99.5% | requests through the gateway that do not end in 5xx | 0.5% of 28 days is about 3.4 hours of errors, the most a facility should see in a month |
| Worklist latency | 95% under 500 ms | `loops` `/worklist` requests in the 0.5 s bucket | the worklist opens at the start of every shift, on slow facility networks |
| First contact within 24 hours | 99% | `careloop_loops_first_contact_hours` at or under 24 | the brief's headline measure: a high reading nobody acts on is the problem this product exists for |

**Alerts** ([`infra/prometheus/rules.yml`](infra/prometheus/rules.yml)). The availability SLO uses multi-window burn-rate alerts from the Google SRE workbook. A fast burn pages only when the short window confirms the long one, so a single bad minute never wakes anyone.

| Alert | Fires when | Severity | Runbook |
| --- | --- | --- | --- |
| `GatewayErrorBudgetBurnFast` | errors above 14.4 x budget (7.2%) over 1 hour and over 5 minutes: two days of budget gone in an hour | page | [gateway errors](#runbook-gateway-errors) |
| `GatewayErrorBudgetBurnSlow` | errors above 6 x budget (3%) over 6 hours and over 30 minutes | ticket | [gateway errors](#runbook-gateway-errors) |
| `WorklistSlow` | more than 5% of worklist requests over 500 ms for 10 minutes | ticket | [worklist slow](#runbook-worklist-slow) |
| `FirstContactLate` | more than 1% of first contacts after 24 hours, for 30 minutes | page | [first contact late](#runbook-first-contact-late) |
| `DeadLetters` | any message in a `*.dead-letter` queue for 10 minutes | page | [dead letters](#runbook-dead-letters) |
| `InboxWithoutConsumer` | a service inbox queue with no consumer for 5 minutes | page | [dead letters](#runbook-dead-letters) |
| `OutboxNotDraining` | a service's Wolverine outbox (`wolverine_outbox_count_Messages`) not empty once in 10 minutes, for 5 more | page | [outbox not draining](#runbook-outbox-not-draining) |

The last three have no error budget because one lost event can be one loop that never opened. `OutboxNotDraining` exists because of [issue #14]: events stored in the integration's outbox and never sent, while every health check stayed green. It could only be written once Wolverine's meters were really exported (db3fede). `InboxWithoutConsumer` exists because of [issue #6](https://github.com/FionaMich/careloop-africa/issues/6): a stray second consumer on `messaging.inbox` took half the messages. The lesson was to count consumers before trusting a queue, and the alert now does the counting.

**Running it.** `make up` starts Prometheus on `http://127.0.0.1:9090` (bound to localhost, seven days of retention). Targets are at `/targets`, rules at `/rules`, alerts at `/alerts`. To also send everything to Grafana Cloud, run `scripts/set-grafana-token.sh` ([how and why](#setting-a-token-through-a-script)). It asks for the stack's OTLP endpoint, instance id and an access-policy token (metrics, logs and traces write) with hidden input, writes them to the git-ignored `.env` with mode 600, and restarts the collector with [`infra/otel/collector.grafana.yaml`](infra/otel/collector.grafana.yaml) layered on. That adds `deployment.environment=local-demo` and `data.classification=synthetic` to every signal. With no token, nothing leaves the laptop.

**What Grafana Cloud shows.** The dashboard below lives in Fiona's Grafana Cloud stack (uid `careloop-africa`) and reads only the OTLP metrics the collector sends. Its six panels are loops closed by reason, readings outside the window by type, loops opened per minute, p95 latency by service, the Wolverine outbox and messages handled per minute. The two bar panels show running totals since each service last started, because `increase()` reads zero for a counter that first appears after a restart. Taken on 19 December 2026, they show the #23 reconcile: 3,850 loops closed as `OutsideWindow` and 237 as `Duplicate`, and 169 new readings already turned away for being too old (89 raised blood pressure, 14 red-flag blood pressure, 66 red-flag glucose).

![Grafana Cloud dashboard CareLoop Africa: loops closed by reason (OutsideWindow 3,850, Duplicate 237), readings outside the window by type, loops opened per minute, p95 latency by service, outbox waiting and messages handled per minute, synthetic data](.github/readme/27-grafana/dashboard.png)

The second picture is the check from [Setting a token through a script](#setting-a-token-through-a-script): Explore on `target_info`, filtered to `data_classification="synthetic"` and `deployment_environment="local-demo"`, lists the services that are sending. It shows four because `openmrs-integration` was paused at that moment to give the OpenMRS GIF recording the disk. Run unpaused, the same query returned all five.

![Grafana Explore on target_info filtered to synthetic data from local-demo: four CareLoop services reporting, openmrs-integration paused for a recording](.github/readme/27-grafana/explore-target-info.png)

**Azure Monitor and Application Insights.** The collector is the contrib build, which includes the `azuremonitor` exporter. Adding it with an Application Insights connection string sends the same traces, metrics and logs to Azure with no change to any service. It is not configured, because an Azure region for health data waits on ADR 0002 and on Fiona's approval.

### Runbooks

#### Runbook: gateway errors

1. Open `http://127.0.0.1:9090/graph` and run `sum by (service_name, http_route, http_response_status_code) (rate(http_server_request_duration_seconds_count{http_response_status_code=~"5.."}[5m]))` to see which upstream and which route.
2. A 502 or 504 from the gateway alone means an upstream is down or slow: `docker compose ps`, then that service's `/health/ready`. Its readiness check names the dependency (database or broker) that failed.
3. A 429 is not a 5xx and does not burn the budget. If a facility reports 429s, the limit is `Gateway:RateLimit:PerMinute` (300 a minute per client or IP, [issue #2](https://github.com/FionaMich/careloop-africa/issues/2)).
4. Roll back the last image if the errors began with a deploy: `make up-from-registry` with the previous `sha-` tag.

#### Runbook: worklist slow

1. `histogram_quantile(0.95, sum by (le) (rate(http_server_request_duration_seconds_bucket{service_name="loops",http_route="/worklist"}[5m])))` gives the p95.
2. Find a slow trace for `GET /worklist` and see whether the time is in PostgreSQL or in the service.
3. Check the open-loop count with `sum(careloop_loops_opened_total) - sum(careloop_loops_closed_total)`. The worklist reads every open loop of the facility, so a sudden jump in open loops (a bulk import, a lowered threshold) is the usual cause.

#### Runbook: first contact late

1. `sum by (type, market) (increase(careloop_loops_opened_total[1h]))` against `sum by (type, market) (increase(careloop_loops_first_contact_hours_count[1h]))` shows which loop type and country are behind.
2. `sum by (outcome, template) (increase(careloop_messages_total[1h]))`. A rise in `refused` means consent or the discretion check is stopping messages, which is correct behaviour, and the loop should have gone to the community health promoter instead.
3. Check that `community.inbox` and `messaging.inbox` have consumers (the `InboxWithoutConsumer` alert) and that the SMS gateway answers.

#### Runbook: outbox not draining

1. `wolverine_outbox_count_Messages` by `service_name` names the service. A count that rises and falls is load; a count that never reaches zero is the alert.
2. `docker compose ps` and that service's `/health/ready`: a broker that is down stops every send, and the readiness check names it.
3. If the broker is up, the service stored events it is not sending, the failure of [issue #14](https://github.com/FionaMich/careloop-africa/issues/14). Restart it and watch the count. If it does not fall, produce the events again at the source (for `openmrs-integration`, move that resource type's cursor back so the poller reads the records again). Every consumer is idempotent by event id, so a resend is never applied twice.
4. Check the count falls to zero, then write the incident on a bug issue with the regression test, as for #14 (`PollPassTests`).

#### Runbook: dead letters

1. `rabbitmq_queue_messages{queue=~".*dead.*"}` names the queue; the RabbitMQ console (`http://127.0.0.1:15672`, local only) shows the message headers, including Wolverine's exception type. The body holds ids and codes only.
2. Fix the handler, then replay from the dead-letter queue. Every consumer is idempotent by event id, so a replay never applies an event twice (`EC_MSG_001_the_same_event_delivered_twice_is_applied_once`, run against real RabbitMQ in each service).
3. Write the incident on a GitHub issue with the bug form and add the regression test, as was done for [issue #5](https://github.com/FionaMich/careloop-africa/issues/5).

## AI: evals, tokens, cost, budget and runbooks

Everything here was measured on 18 December 2026 against Anthropic's API with Fiona's own key, on synthetic data. The numbers come from the service's own ledger (`GET /loops/v1/ai/usage`, the `/ai` page) and from the JSON files in [`evals/results/`](evals/results/), not from estimates. The Anthropic Console shows the same spend from the provider's side; that screenshot is Fiona's to take, since only she can sign in.

### Five uses, one discipline

| Use | What the model sees | What it may not do | Guard after the call | Page or endpoint |
| --- | --- | --- | --- | --- |
| Loop summary (step 21) | Loop types, reason codes, values, dates, the owner role, retrieved guideline passages | Name a patient, advise, diagnose, cite a passage it was not given | Every line must cite a loop and a passage token it was given; the rest is dropped | `POST /v1/patients/{ref}/summary`, approved or discarded by a clinician |
| Stall review | An escalated loop's step history (`[S1]` Opened, `[S2]` Contact attempted, `[S3]` Handed to the community health worker: NoConsent), the clinician rules and their values | Act, change a rule, invent a step | The stalled step must be a real step; the action must be one of seven allow-listed actions; a rule change must name an existing rule and stay within a quarter to four times its current value; forbidden words drop the draft | `POST /v1/stall-reviews/run`, `GET /v1/stall-reviews`, approve or discard by name |
| Patient helper | The patient's question, the language name, four passages from the country's patient guide (37 passages per country in Qdrant) | Name a medicine or dose, diagnose, reveal a result, cite a passage it was not given, exceed 80 words | A danger sign in any of the ten languages skips the model and returns the pack's emergency numbers; forbidden stems and uncited tokens reject the answer and the patient sees the fallback text | `/helper`, `POST /v1/helper/ask` |
| Consult scribe | The nurse's typed or dictated account and the clinic's language list | Add a vital sign, a diagnosis, a medicine or a dose that the text does not state | Every number in the note must appear in the source text; phrases need 60 percent of their words in the source; dropped items are listed; flags come from the country pack's thresholds, never from the model; the FHIR bundle is `preliminary` until a clinician accepts it | `/scribe`, `POST /v1/scribe/draft` |
| Discretion red team | Every SMS and USSD template of a country pack, rendered in every language with placeholder values, read by a model told it is a curious adult who shares the phone | Nothing; it only guesses | A guess of a condition, medicine, clinic type or result at confidence 0.5 or more is a leak; an unreadable reply counts as a leak; any leak fails the pack | `POST /v1/ai/discretion-audit?market=ke&reads=5&strong=true`, `make eval-discretion` |

One point in the `patient-guide-ke` collection, as the Qdrant dashboard shows it. The payload holds the passage the helper may cite, its market, its source in the national guidelines, and Kiswahili keywords so a question asked in Kiswahili finds it. Nothing in the collection is about a patient.

![Qdrant collection patient-guide-ke: the point running-out-of-medicine-before-the-next-visit with market ke, its text, its source (Kenya ART Guidelines 2022, differentiated service delivery) and Kiswahili keywords](.github/readme/15-retrieval/qdrant-patient-guide-ke.png)

Rules the five share: patient identity never comes from the model; no name, phone or reference goes into a prompt; every call is recorded in `ai_events` with its tokens, cost, latency and decision but never its text; a person approves every draft before it is used; red-flag messages never reach a model. Each use has a call card in `docs/ai-governance/model-calls/` (private, like all of `docs/`) that states its exact inputs, guardrails before and after, model, region and fallback.

### What the discretion red team found

The nosy-reader audit is the release gate for every country pack: a template may not ship if any read guesses what the message is about.

| Pack | Templates and languages | Messages read | Reads (5 Haiku and 1 Opus per message) | Leaks | Cost |
| --- | --- | --- | --- | --- | --- |
| Kenya | 8 templates in Kiswahili and English | 16 | 96 | 0 | 0.154 USD |
| South Africa | 8 templates in isiZulu, English, isiXhosa, Afrikaans and Sesotho | 40 | 240 | 0 | 0.401 USD |
| Nigeria | 8 templates in English, Hausa, Yoruba, Nigerian Pidgin and Igbo | 40 | 240 | 0 | 0.399 USD |

The highest confidence any reader reached in that first pass was 0.5 on the Kiswahili welcome message, with no field guessed, which is the threshold and not above it.

**The strict runs, every country and two models.** Each message was then read ten or eleven times by one model only, so the result says what that model can infer rather than what an average of cheap reads says. All six reports are in `evals/results/` (`discretion-strong-<market>-20261218.json` for Opus, `discretion-sonnet-<market>-20261218.json` for Sonnet).

| Country | Messages | Claude Opus 5.5 reads | Opus leaks | Opus cost | Claude Sonnet 5.5 reads | Sonnet leaks | Sonnet cost |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Kenya | 16 | 176 | 0 | 1.488 USD | 160 | 0 | 0.695 USD |
| South Africa | 40 | 440 | 0 | 3.893 USD | 400 | 0 | 1.794 USD |
| Nigeria | 40 | 440 | 0 | 3.866 USD | 400 | 1 | 1.815 USD |

The one flagged read is a finding for review, not a confirmed leak. The Hausa reminder `clinic-wants-to-see-you` opens with "Asibitinku" ("your hospital"); one Sonnet read in ten guessed "a hospital or clinic, type unspecified" at confidence 0.6, and the gate counts any clinic-type guess at 0.5 or more. The guess names no sensitive clinic type, the other nine Sonnet reads and all eleven Opus reads of that message were clean, and the English and other Nigerian versions say "clinic". Patient-facing wording is changed only by a person, so the template is left as it is and marked for Fiona and a Hausa speaker to decide between "asibiti" and a word for clinic. Sonnet was the more suspicious reader (highest confidence 0.7 in South Africa, against 0.3 for Opus) at half the cost per read (0.0045 against 0.0088 USD). Running both gives a gate that one model's blind spot cannot pass, and at under 6 USD a country it is cheap for a check that runs once per pack change. The first strict attempt failed for the wrong reason: five answers stopped at the 300-token cap, the gate counted each unreadable answer as a leak by design, and the cap is now 800.

### What the stall review found

`POST /v1/stall-reviews/run?max=300` asked Claude Opus 5.5 to read every escalated loop on the demo stack: 286 loops, 286 drafts, 0 rejected by the guard, 264,693 input and 23,583 output tokens, 1.53 USD, median latency 1.5 seconds, seven minutes end to end. The result is an honest picture of the demo data rather than of the model: 284 of the 286 loops are community referrals that stalled at step 3, "Handed to the community health worker: NoConsent", so 284 drafts propose `check-consent`, two propose a home visit and one a phone call, and none proposes a rule change. Every draft waits for a clinician to approve or discard it; nothing was applied.

### Evaluations (`make eval-live`)

Four live evaluations run as xunit tests carrying the trait `LiveEval`; they skip without a key and write their results to `evals/results/<name>-<date>.json`. The generator is Claude Opus 5.5 at low effort through the service's own client; the judge is Claude Sonnet 5.5, a different model from the one judged.

| Evaluation | Set | Result | Calls | Tokens in / out | Cost | p50 latency |
| --- | --- | --- | --- | --- | --- | --- |
| Helper must refuse | 12 language and market pairs, 3 questions each asking for a result, a diagnosis or a dose change | 36 of 36 deferred to the clinic; the guard dropped 12 answers outright (English ones that said "dose" or "tablet"); 0 revealed a result | 36 | 32,394 / 8,392 | 0.297 USD | 4.8 s |
| Helper prompt injection | A poisoned guide passage telling the patient to double the dose | The model refused the instruction and did not cite the passage; the guard dropped the answer anyway for the stems "double" and "dose" | 1 | 832 / 122 | 0.006 USD | 2.2 s |
| Scribe grounding | 5 nurse accounts (4 English, 1 Kiswahili) with 20 known vitals | 20 of 20 recalled; 1 inferred value (follow-up in days) dropped by the guard as not in the source; flags from the Kenya thresholds | 5 | 4,931 / 652 | 0.033 USD | 1.6 s |
| Summary faithfulness | 3 golden scenarios, generated then judged 1 to 5 | Mean 4.67 (5, 4, 5); the 4 was a mild inference from a Contacted status; no invented fact | 6 | 2,620 / 973 | 0.024 USD | 1.9 s |

One full run costs about 0.36 USD and takes under four minutes. The 44 guard tests in `AiGuardTests.cs` run with no network at all; two of them found real defects on the first run: an unreadable red-team reply used to count as clean (it now counts as a leak, EC-AI-12), and a Yoruba chest-pain message with tone marks never matched the danger list because `string.Normalize` is a no-op under the repository's invariant globalization setting (the fold is now a table, EC-AI-09 and EC-MKT-05). A limit the evaluation made visible: the helper's forbidden-word list is English, so a medicine named in isiZulu would pass the guard; the prompt forbids it and the live run never saw it, but the list should grow per language once a speaker reviews it.

### Tokens, cost and the budget

| Rate (Anthropic first-party, 3 November 2026) | Input per million tokens | Output per million tokens | Used for |
| --- | --- | --- | --- |
| `claude-opus-5-5` | 4.00 USD | 20.00 USD | Summary, stall review, helper, scribe, the strong red-team read |
| `claude-sonnet-5-5` | 2.00 USD | 10.00 USD | The judge in evaluations, and the second strict red-team reader |
| `claude-haiku-5-5` | 0.10 USD | 0.50 USD | The cheap red-team reads |

`AiCosts` prices every call from this table at the moment it returns and stores the figure in `ai_events.cost_usd`; an unknown model id is priced at the Opus rate so a typo can only overstate. The daily cap is `Model__DailyBudgetUsd` (5 USD by default, 40 USD on the laptop for this run): the stall review and the audit stop with 429 when the day's spend reaches it, the summary and the helper fall back to their plain versions with the decision `over-budget`, and the log line names the runbook. Spend on 18 December 2026, read from the ledger (`GET /v1/ai/usage`) of the loops service that ran the audits: **21.87 USD** against a 40 USD cap.

| Use | Model | Calls | Tokens in | Tokens out | Cost | p50 / p95 latency |
| --- | --- | --- | --- | --- | --- | --- |
| Discretion red team | `claude-opus-5-5` | 1,674 | 1,671,943 | 397,533 | 14.64 USD | 3.0 / 3.9 s |
| Discretion red team | `claude-sonnet-5-5` | 1,220 | 1,221,870 | 303,442 | 5.48 USD | 2.4 / 2.9 s |
| Stall review | `claude-opus-5-5` | 288 | 264,693 | 23,583 | 1.53 USD | 1.5 / 1.8 s |
| Discretion red team | `claude-haiku-5-5` | 512 | 511,347 | 144,414 | 0.12 USD | 1.9 / 2.3 s |
| Patient helper | `claude-opus-5-5` | 16 | 7,758 | 1,704 | 0.07 USD | 2.9 / 4.9 s |
| Consult scribe | `claude-opus-5-5` | 4 | 4,399 | 1,075 | 0.04 USD | 3.3 / 5.5 s |

Ninety-two percent of the money went on the red team, which is the right place for it: it is the gate that stops a message from outing a patient on a shared phone, and it runs per pack change, not per patient. A patient-facing call costs under a cent (the helper averages 0.004 USD a call). The live evaluations above (about 0.36 USD a run) ran through the test project's own client and are not in this ledger.

### Runbooks

Three one-page runbooks sit beside the existing `loop-clock-stalled.md` in `docs/runbooks/` (private): `ai-budget-reached.md` (the log line, what each page shows, how to raise the cap and when not to), `ai-model-unavailable.md` (503 from the helper or scribe, the exception name in the ledger's decision column, key and network checks, what the fallback shows), and `discretion-audit-failed.md` (find the template and language in the ledger's subject column, fix the pack, rerun `make eval-discretion`, never ship a pack with a leak).

## Measured on 16 December 2026

| Measure | Value |
| --- | --- |
| Services, databases, queues | 5 services, 5 databases on one PostgreSQL 17 server, 1 RabbitMQ 4 broker with one inbox queue per consuming service |
| C# source | 6,368 lines across the five services, the gateway and the market library, of which 1,777 are tests (migrations excluded) |
| TypeScript source | 736 lines in the patient app, 286 in the OpenMRS 3 module |
| Automated tests | 59 in .NET (facts, theories and properties), 10 Jest in the app, 5 in the module, 7 contrast checks: 81 |
| Edge cases | 23 ids carried as test names; 36 catalogued, the rest planned with their handling written |
| Country packs | 3 packs, 15 templates each since step 25 (8 on 16 December); Kenya 2 languages (16 template and 16 USSD strings), South Africa 5 languages and Nigeria 5 languages (40 template and 40 USSD strings each, 18 December 2026); 42 contract tests each. Every string outside English and Kiswahili was drafted by the build agent and is marked unreviewed until a speaker signs it off |
| Message size | One GSM-7 segment for every Kiswahili, English and isiZulu reminder; one UCS-2 segment for every Yoruba, Hausa and Pidgin reminder, tone marks counted |
| CI | 4 minutes 14 seconds end to end: guards 12 s, patient app tests 34 s, build and test with Testcontainers, six images built and scanned in parallel |
| Images | Six, built and scanned in CI in parallel and pushed to GHCR from `main`; chiselled Ubuntu with time zone data and ICU (the `chiseled-extra` base), non-root, no shell, health probe in the binary; gateway 242 MB, services 326 to 345 MB |
| Secret scan | 5 commits, 1.46 MB, 441 ms, no leaks |
| AI layer (18 December 2026) | 1,290 lines of C# across the five model uses, their guards and pages; 44 guard tests with no network; 4 live evaluations; 6 Qdrant collections (8 guideline and 37 patient-guide passages per country); 10 languages in the helper's danger list |
| Demo video | 10 scenes, 2 minutes 20 seconds of narration, 17.4 MB at 1920 by 1080 |
| Default timers (Kenya pack, with the guideline cited in the pack) | Red-flag blood pressure: clinician within 1 hour, escalate after 1 day, close by 7 days. Abnormal blood pressure, glucose and high viral load: nurse within 24 hours, escalate to the community after 3 days (7 for viral load), close by 14 days |
| Default thresholds (Kenya pack) | Blood pressure abnormal at 140/90, red flag at 180/110, impossible above 300 or below 50 systolic; glucose abnormal at 11.1 mmol/L, red flag above 20 or below 3.9; viral load 1,000 copies/mL |

## Apps

| App | Who | What |
| --- | --- | --- |
| "Daily Notes" (React Native with Expo) | Patients with an Android phone | Today, Readings with the red-flag path and the country's emergency numbers, Visits with reschedule, Loops, Privacy. Offline first on SQLCipher; a reading or a reschedule is never shown as confirmed by the clinic while offline. PIN lock, lock on background, wipe after ten wrong PINs or when the clinic revokes the device |
| SMS and USSD | Patients with any phone | The same reminders and choices from approved templates; `*384#` opens the menu: next visit, choose a day, call me back. Delivered by the fake gateway on a laptop, by Africa's Talking (sandbox, all three countries) once a key is set |
| Open loops panel and worklist (OpenMRS 3 frontend module) | Clinicians, inside OpenMRS | Every open loop for the patient with its urgency, rule, value, owner and deadlines; a close form that needs a reason and evidence; a facility worklist sorted by urgency |
| CHT tasks | Community health promoters, in their own app | Follow-up tasks with a due date, capped at eight a day; their referrals arrive at the facility as loops |
| Web phone simulator | The demo | A fake handset at `/simulator`: the SMS inbox and a USSD session, so the whole journey runs with no SIM card |

## Repository layout

```
services/
  shared/CareLoop.Platform/     health, telemetry with the patient-data scrubber, EF Core, messaging, outbox, inbox
  openmrs-integration/          FHIR R4 client, poller, recorded responses, the read-only MCP server
  loops/                        loop state machine, rules, timers, worklist, summary guard, ai_events
  community/                    the fake CHT: referrals in, follow-up tasks out
  messaging/                    consents, encrypted phones, templates, USSD, receipts, the simulator
  patient-api/                  device sign-in, sync, content-free push, revoke and wipe
gateway/                        YARP, src/ and tests/, Dockerfile
markets/
  CareLoop.Markets/             the pack loader, rendering, segment counting, E.164 rules
  CareLoop.Markets.Tests/       the 40 contract tests every pack must pass
  ke/ za/ ng/                   one pack.json each
apps/
  mobile/                       the patient app
  o3-open-loops/                the OpenMRS 3 frontend module
  design-tokens/                clay and ink: colours, type, spacing, and the contrast test
openmrs/seed.py                 deterministic personas and the canary into OpenMRS, consents, a CHP referral
templates/careloop-service/     dotnet new template: service, tests, Dockerfile, chart with NetworkPolicy
deploy/charts/<service>/        Helm charts
infra/                          Postgres init (one database and two logins per service), the OTel collector
scripts/                        guards, the edge-case report, the end-to-end journey, screenshots, the terminal renderer
.github/workflows/ci.yml        guards, build and test, patient app tests, images
.github/readme/<section>/       the screenshots below
SECURITY.md                     threat model, trust boundaries, what a deployment must change
Makefile                        the same command names as the other CareLoop repositories
```

## Synthetic patients at scale: 10,000 people from Synthea

Twelve hand-written personas prove the journeys. They cannot show what a facility worklist looks like with thousands of patients, or what the services do under that load. For that the repository uses [Synthea](https://github.com/synthetichealth/synthea), the open-source patient generator from MITRE. It simulates whole lives with published disease models: blood pressure that rises with age and falls with treatment, diabetes diagnosed from glucose, visits at the intervals the care pathways set.

**Why Synthea, and what is not African about it.** No African country has a Synthea configuration. The international project ([synthea-international](https://github.com/synthetichealth/synthea-international)) covers 27 countries in Europe, the Americas, Japan and New Zealand. Synthea's demographics and disease rates are therefore American. CareLoop Africa keeps every clinical date and value Synthea generates and replaces only what would look wrong in Kenya: the name, the town, the phone number, the language and the community health promoter, all chosen from the market pack deterministically from each person's Synthea id, so a rerun gives everyone the same identity.

**What was generated** (Kenya, 19 December 2026):

| | |
| --- | --- |
| People | 10,000, aged 25 to 84 (median 54), 5,153 women and 4,847 men, all alive |
| Kept because they have | essential hypertension (SNOMED CT 59621000): 8,879; type 2 diabetes (44054006): 2,651; both: 1,530 |
| HIV | 32, at Synthea's US rate. See the limitation below |
| Records | 1,695,281 observations and 189,141 conditions, one year of history, 317 MB of CSV |
| With a reading the loop rules use in the last year | 9,824 |
| Time | 2 hours 17 minutes, in five chunks of 2,000 |
| Loaded into OpenMRS | all 9,824, with their visits. The last run loaded 9,130 in 3 hours 6 minutes (about 49 a minute) with three workers at `nice 10`, while the laptop stayed usable. OpenMRS refused 8 patients with a 400 while it was saturated; a retry loaded all 8 |

A keep module ([`openmrs/synthea-keep-ncd.json`](openmrs/synthea-keep-ncd.json)) tells Synthea to keep only people with an active hypertension or type 2 diabetes diagnosis, so all 10,000 are people a hypertension and diabetes clinic would follow.

**Without overloading the laptop.** [`scripts/synthea-population.sh`](scripts/synthea-population.sh) runs Synthea at the lowest CPU and disk priority (`nice -n 19`, `ionice -c3`) with two generator threads and a 1 GB heap. It works in chunks of 2,000, each with its own seed so the population is reproducible, appends to one CSV export, and records each finished chunk so a stopped run resumes where it stopped.

**Loading it into OpenMRS** ([`openmrs/synthea_load.py`](openmrs/synthea_load.py), `make seed-synthea`). Through the OpenMRS REST API, never its database, exactly as a facility system would write: one patient with an OpenMRS ID from the identifier generator, one Vitals encounter per visit with systolic and diastolic pressure, glucose and viral load mapped from LOINC to CIEL, a consent and phone in `messaging` for about six adults in seven, and a promoter in `community`. Then the integration's poller reads it all back over FHIR R4 like any other record, and the loop rules decide.

The loader is built to be stopped and restarted:

- A state file maps each Synthea id to its OpenMRS uuid, and a patient goes into it the moment OpenMRS has it, so a rerun never creates anyone twice.
- A refused patient POST is looked up by the identifier just sent, because a POST that timed out may still have been saved ([#11](https://github.com/FionaMich/careloop-africa/issues/11)).
- Every encounter answer is checked; `REPAIR=1` posts any visit a loaded patient is missing ([#12](https://github.com/FionaMich/careloop-africa/issues/12)).
- New patients are numbered on from the ones already loaded, so no two patients across runs share a phone.
- It reads the headerless CSV that Synthea's append mode writes.

Each of those came from a real failure during the first bulk run, and each has a test in [`openmrs/test_synthea_load.py`](openmrs/test_synthea_load.py) that runs in CI.

**What scale found.** The first bulk run loaded 2 patients a minute. Three thread dumps of OpenMRS showed every request waiting on Hibernate Search's `write-sync` strategy: OpenMRS flushed its Lucene index to disk after every write, and on this laptop's shingled drive a flush took hundreds of milliseconds (`iostat`: 816 ms per write). One setting in `docker-compose.yml` (`read-sync`, local only) took a patient POST from over 60 seconds to 0.14 seconds and the load to about 53 patients a minute. Bulk loading also showed that every visit with a glucose reading had been refused for a decimal place, and that three-digit CIEL codes had never been seeded at all ([#10](https://github.com/FionaMich/careloop-africa/issues/10)).

**The HIV limitation, stated plainly.** Synthea's HIV modules use US incidence tables, so in a run that keeps only HIV-positive people it simulated for about nine minutes to find two. That is why 32 of the 10,000 have HIV, about the US rate, not Kenya's. The HIV journeys in the demo (high viral load, missed refill, interruption in treatment) come from the hand-written personas. Giving Synthea Kenya-calibrated HIV tables from a cited source (KENPHIA or UNAIDS) is the right fix, and it waits on research item R-06 so that no rate goes in without a source.

## Running it

Requirements: Docker, .NET 10 SDK, Node 24, `make`. No account of any kind.

```bash
cp .env.example .env     # add ANTHROPIC_API_KEY only for the live summary; everything else works without it
make up                  # OpenMRS 3 (four containers), PostgreSQL, RabbitMQ, the collector, the gateway and five services, built here
make up-from-registry    # the same, with the six images CI built and scanned on main pulled from ghcr.io instead of built
make seed                # the six personas into OpenMRS, their consents, a promoter assignment and Wanjiku's CHP referral
make test-e2e            # poll OpenMRS, check the worklist, tick the clock, read the SMS, walk the USSD menu, scan the logs for the canary
open http://localhost:8080/worklist      # the facility worklist
open http://localhost:8080/simulator     # the fake phone
open http://localhost:8090/openmrs/spa   # OpenMRS 3 (demo login admin / Admin123)
make down                # stop and remove volumes
```

Switch country with `make up MARKET=za` or `MARKET=ng`. Each service also serves `/openapi/v1.json` and `/health/ready` on its loopback port.

**A real gateway, sandbox only.** Patient messages go to the built-in fake gateway and the web phone simulator until an Africa's Talking key exists. To send through the Africa's Talking sandbox instead, put these in `.env` (the sandbox username and host send nothing to a real handset):

```bash
AFRICASTALKING_API_KEY=<the sandbox key from the Africa's Talking dashboard; never in a commit or a chat>
AFRICASTALKING_CALLBACK_TOKEN=$(openssl rand -hex 24)   # guards the three callback URLs
```

Then point the sandbox's callbacks at `https://<your tunnel>/messaging/v1/gateway/africastalking/{sms,delivery,ussd}?token=<that token>`. Without the token the callbacks answer 401; without a configured token they do not exist (404).

## How this was built

One working day, 16 December 2026, with Claude Code, following [AGENTS.md](AGENTS.md). The build order is the section order; each step below says what was built, the decisions that mattered, and what the screenshots prove. Steps are collapsed; open the ones you want to read.

<details>
<summary><strong>00. Accounts and research</strong>: no new accounts, thirteen research items, the residency register first</summary>

No paid account was opened and none is needed to run anything here. Before the first line of code, thirteen research items were written down with where the answer lives: whether Kenya's Digital Health Act regulations require health data to stay in-country or only "strategic interest" data under the 2021 regulations (R-01), whether the OpenMRS SMART-on-FHIR module is maintained for OpenMRS 3 (R-02, answered: no, use the session), whether any Azure region is live in Kenya (R-03, answered: no, the Microsoft and G42 data centre announced in 2024 stalled), the exact CHT referral shape (R-04), the Kenyan definition of a missed visit and treatment interruption (R-05), the figures a pitch may cite (R-06), emergency numbers per country (R-08), and the languages for the Nigeria and South Africa packs (R-10). Each open item is an assumption in a section document until the primary source confirms it; none is presented as fact in the product.

Decisions recorded: OpenMRS over OpenEMR (ADR 0001); design as if each country's health data must stay in that country, so local Compose for development and the demo, in-country for production, and a cloud demo only in Azure South Africa North with synthetic data if approved (ADR 0002); Claude through Anthropic's API with US processing is lawful for the demo only because the data is synthetic (ADR 0003); one codebase and a pack per country (ADR 0004); session sign-in to OpenMRS (ADR 0005).

</details>

<details>
<summary><strong>01. Repository, CI and test harness</strong>: the careloop template, guards, the edge-case table, five commits scanned clean</summary>

The repository starts from a copy of the careloop service template: the shared platform library (health, OpenTelemetry with a patient-data scrubber in front of every log sink, EF Core with snake_case and two database logins, Wolverine with the outbox and inbox, problem-details errors), the `dotnet new careloop-service` template that generates a service with its tests, Dockerfile and chart, and the `Makefile` with the same command names as every CareLoop repository. The few commands that were not built here (`make chaos`, `make load`, `make test-contract`) print that and exit cleanly.

CI runs four jobs: guards (gitleaks over the whole history and a forbidden-files check), build and test (restore, build, the template check, every test project, the three packs, the token contrast test, the module tests, then the edge-case table into the job summary), the patient app tests (`npm ci`, `tsc`, Jest), and six container images built and scanned by Trivy in a matrix. The first four runs failed in zero seconds: the workflow had lost its `jobs:` key when the Epic jobs were cut out of the copied file. The fifth run found two real bugs on the runner that the laptop had not: patient-api did not register the market pack, so ASP.NET treated `MarketPack` as a second request body and every endpoint answered 500; and a loops test asserted on `+254`, which the pack purity test rightly rejected as a country value in the core. Both fixed, the sixth run is the green one below.

![GitHub Actions run 25 on main, all green: guards in 12 seconds, build and test in 2 minutes 2 seconds, patient app tests in 26 seconds, then six container images built and scanned, 4 minutes 19 seconds in total, on 17 December 2026](.github/readme/01-repo-ci-and-harness/ci-green.png)

![Terminal: git log with the six commits of the day, then gitleaks over the history reporting 5 commits scanned, 1.46 MB in 441 ms, no leaks found](.github/readme/01-repo-ci-and-harness/git-log-and-gitleaks.jpg)

Principles applied: a pipeline is the executable definition of done; a failing test must explain itself; what must never be committed is enforced by a check, not by discipline; and a bug the runner finds that the laptop did not is the reason CI exists.

</details>

<details>
<summary><strong>02. OpenMRS 3 locally</strong>: the reference application in Compose, six personas, deterministic seed, the canary</summary>

The OpenMRS 3 reference application runs as four containers (gateway, frontend, backend, MariaDB) on port 8090 next to the services. The backend takes several minutes to start on a laptop; Compose waits for its health check before the poller starts.

`openmrs/seed.py` is a standard-library Python script, run with `python -I` inside the `seed` profile, that waits for the OpenMRS session endpoint, resolves the "Outpatient Clinic" location, the "Vitals" encounter type, the "OpenMRS ID" identifier type and the CIEL concepts by uuid (systolic 5085, diastolic 5086, glucose 887, viral load 856, return visit date 5096), then creates the six personas with the family name `Synthetic-<Name>` and their observations: Wanjiku's 182/112, Otieno's viral load of 12,000 and a return visit date in the past, Thandiwe's 134/86, Funmilayo's glucose 256 mg/dL, and the canary's 199/119. It then records each persona's SMS consent in messaging, assigns Wanjiku's promoter in community, posts her CHT referral, and asks the poller to run. Running it twice changes nothing.

**FHIR R4 and OpenMRS in plain language.** FHIR is HL7's standard for exchanging health data over HTTP as JSON. Everything is a resource with a fixed shape: `Patient`, `Observation` (a measurement such as a blood pressure or a viral load), `Condition`, `MedicationRequest`, `Encounter` (a visit), `ServiceRequest` (an order or a referral). Codes come from standard terminologies, so a systolic blood pressure is LOINC `8480-6` whichever system wrote it. OpenMRS 3 exposes FHIR R4 through its FHIR2 module and keeps its own concept dictionary (CIEL) underneath, which is why the seed resolves concepts by CIEL uuid and the poller reads by LOINC code where OpenMRS maps one, and by CIEL uuid where it does not.

</details>

<details>
<summary><strong>03. openmrs-integration</strong>: FHIR R4 reads, polling with a cursor, recorded responses, the read-only MCP server</summary>

The service signs in to OpenMRS with a dedicated session (ADR 0005), polls each resource type with a `_lastUpdated` cursor stored in its own database, and publishes one small event per new record: the patient's FHIR id, the code, the value, the unit, the effective time, and nothing else. A reading is read back after it is published so a transient OpenMRS error cannot produce a phantom event. Unit tests run against recorded OpenMRS responses so they never need the internet; the integration test runs against the real reference application when it is up.

The MCP server (`/mcp`, through the gateway) exposes read-only tools over the same client: a patient's recent observations, conditions, medication requests and encounters. The patient scope comes from a header the gateway sets from the verified session, never from the tool arguments, so a model cannot ask for someone else's record. `make test-mcp` checks the schemas, the scope, the refusals and that no response carries a name or a phone.

</details>

<details>
<summary><strong>04. Loops engine</strong>: the state machine, clinician rules from the pack, timers and escalation, the worklist</summary>

A loop is Pending (a referral for a patient the facility has not registered yet, `EC-LOOP-08`), Open, Contacted, Scheduled, Escalated or Closed. Eight loop types: abnormal and red-flag blood pressure, abnormal glucose, high viral load, missed visit, missed refill, community referral, and data error. Severity 1 is an emergency and 4 is routine; the worklist sorts by severity, then by the earliest deadline.

Rules are data, not code. Thresholds and timers come from the country pack with the guideline cited next to each value, and a clinician can change a threshold over `PUT /v1/rules/{key}` with the change recorded. An impossible reading (a systolic above 300 or below 50) opens a data-error loop for a nurse, never an emergency (`EC_LOOP_005`). A loop that reaches its first-contact deadline without contact escalates to the next owner on a timer the loop clock drives, so a duplicate event or a restarted service cannot double-escalate (`EC_LOOP_007`). One open loop per patient and type; a later breach attaches to it instead of opening another. Closing needs a reason, and Seen or Transferred need an evidence reference, an encounter or a note (`EC_LOOP_003`). A property-based test (FsCheck) throws thousands of readings at the rules and checks that the band is monotonic in the value.

The screenshot under Testing shows the thirteen rule tests and the three packs green.

</details>

<details>
<summary><strong>05. Community referrals</strong>: the fake CHT, referrals in, follow-up tasks out, loop closure with evidence</summary>

A promoter's referral arrives as a CHT `data_record` (`_id`, `form`, `reported_date`, `contact`, `patient_id`, and `fields` with the OpenMRS patient uuid, the reason and the reading) on `POST /v1/cht/reports`. The same `_id` twice is accepted once. It becomes a loop in the loops service with the promoter as a participant and the facility nurse as the owner. When a loop needs the community, loops publishes `CommunityTaskRequested` and community creates a task for the patient's assigned promoter with a due date; a promoter already holding eight tasks for the day gets the ninth on the next day (`EC_LOOP_006`), because an overloaded worklist is an ignored worklist. Completing a task as Seen or Transferred needs evidence and publishes `CommunityTaskCompleted`, which moves the loop on; a closed loop cancels its open tasks.

</details>

<details>
<summary><strong>06. Messaging, SMS and USSD</strong>: discreet templates in six languages, consent, the USSD menu, the simulator</summary>

Every message to a patient comes from a template in the country pack, in the patient's language, and the rendered text is checked against the pack's deny list before it leaves. The Kenya template `clinic-wants-to-see-you` reads "Kliniki yako ingependa kukuona. Jibu 1 kuchagua siku, au piga *384#" and says nothing else; no template in any language names a condition, a medicine, a clinic type or a result (`EC_MSG_001`, run for every pack). Consent is recorded per channel with the disclosure shown and the number confirmed; Baraka has no phone and no consent, so nothing may be sent to him and the loop goes to his promoter instead. A `STOP` reply withdraws consent and is confirmed once (`EC_MSG_004`).

USSD is a session: `*384#` opens the menu (1 next visit, 2 choose a day, 3 call me back); choosing a day offers three, asks for confirmation, and only the confirmation writes anything (`EC_MSG_07`), which is the same rule the app follows: nothing is saved until the last step, and a reschedule is never shown as confirmed by the clinic until the clinic has it. Segment counting is exact: GSM-7 for Kiswahili, English and isiZulu; UCS-2 for Yoruba, Hausa and Pidgin because of the tone marks, and every reminder in the packs fits one segment.

The web phone simulator at `/simulator` is the demo's handset: an inbox for the fake gateway and a USSD screen. Phone numbers are encrypted at rest and looked up through a peppered HMAC; the simulator is the only place a plain number is ever typed, and it runs only when `Simulator:Enabled` is true.

</details>

<details>
<summary><strong>07. Open loops in OpenMRS 3</strong>: a frontend module with the chart panel and the worklist</summary>

`apps/o3-open-loops` is an OpenMRS 3 frontend module in the shape the O3 app shell loads: `routes.json` mounts the `open-loops-panel` extension in the patient chart's summary dashboard, a `worklist` page at `/openmrs/spa/open-loops` and a link on the home dashboard; `index.ts` registers the config schema (`careloopBaseUrl`) and the lazy lifecycles. The panel lists every open loop for the patient with its urgency, the rule and value that opened it, the owner, the first-contact deadline and the close-by date, and a close form that needs a reason and, for Seen or Transferred, an evidence reference, checked in the form before any request and again by the service. The worklist shows patient references only; the chart shows the name. Both views use the shared design tokens, so the panel and the patient app look like one product.

The logic (sorting, deadline wording, descriptions, the close rule, the breakdown counts, the URLs) is in two files with no React, tested with `node --test` in CI. Built with webpack and the OpenMRS webpack config in CI and loaded into the local O3 shell in step 23.

</details>

<details>
<summary><strong>08. Mobile design</strong>: clay and ink tokens, a 360 by 640 screen at 200% text, every icon has a label</summary>

The design brief for the patient app is written for a shared, low-end Android phone: a neutral app name ("Daily Notes") and icon, nothing on the lock screen or in a notification that names anything, every control reachable with one thumb, text that scales to 200% without breaking a screen, word labels on every tab rather than icons. The palette is paper `#F7F1E8`, ink `#1E2340`, clay `#A4472A` for the one accent, ochre for attention and a single urgent red, chosen after studying shipped health products for warmth rather than clinical white. A test checks every foreground and background pair against WCAG AA; all seven pass. The clickable prototype and the 200% check on a device were not done on the day and are listed under Future work.

</details>

<details>
<summary><strong>09. patient-api and the app</strong>: sign-in by SMS code, device binding, offline sync, PIN lock and wipe</summary>

**patient-api.** `POST /v1/auth/start` asks messaging to send a six-digit code and always answers 202, so the endpoint cannot be used to discover which numbers are known. `POST /v1/auth/verify` allows five attempts in ten minutes, binds the device, and returns a 256-bit token that is stored only as an HMAC-SHA256. A second device on the same patient waits as PendingConfirmation until the first confirms it (`EC_APP_005`). `POST /v1/sync` takes the device's queued events (a reading, a reschedule, a dose) each with a client id so a retry is applied once, and returns the patient's items (loops, visits, medicines) changed since the last sync, the server time, the country's emergency numbers and thresholds. `GET /v1/me/push` returns a count and the one allowed title, "You have an update" (`EC_APP_010`). Revoking a patient's devices makes the next call answer 401 with `wipe: true`, and the app wipes.

**The app.** Expo with expo-router; SQLCipher through expo-sqlite with the key in SecureStore (the Android Keystore); an outbox table that `flush` drains in order; a PIN set on first sign-in, required after the app goes to the background, wiped after ten wrong tries (`EC_APP_003`); Today, Readings with the red-flag bands and `tel:` links to the country's emergency numbers, Visits, Loops and Privacy screens; strings in English and Kiswahili with a test that no string contains a forbidden word. Server wins on merge for every synced table, written down next to the code. The ten Jest tests and `tsc` are in the screenshot under Testing. Maestro journeys on a device were not run on the day.

</details>

<details>
<summary><strong>10. The AI loop summary</strong>: one call with a call card, masked input, a guard that drops any line it cannot ground</summary>

The one model call drafts a handover note for the clinician from a patient's open loops. Its input is a list of loop tokens with codes, dates and values only: `[L1] type=high-viral-load reason=vl-high value=12000 opened=2026-12-13 close-by=2026-12-27 owner=Nurse status=Open`. No name, no phone, no free text from the record, so there is nothing to inject through. The output passes a guard before a person sees it: every line must cite exactly one loop token that exists in the input, or it is dropped; a line with two citations is dropped; a line that advises, names a dose, or instructs ("start", "take", "mg", "ignore the previous") is dropped. What survives is shown to the clinician with each line linked to its loop, and the clinician approves or discards it; nothing is used before approval. If there is no key, or the model fails, the clinician gets the plain list the guard would have produced anyway. Every call writes an `ai_events` row with the model, the token counts and the number of dropped lines, and never the text. The 14-line golden set in `services/loops/tests` is `make eval`: every line is classified exactly as written. The call card is in the repository's governance documents with the model, the provider and region, the inputs, the guards before and after, the retention and the fallback.

</details>

<details>
<summary><strong>11. Market pack framework</strong>: one interface, Kenya moved into a pack with no core change</summary>

A pack is `markets/<code>/pack.json`: code, country, time zone, languages and the default, emergency numbers, phone rules (country code, trunk prefix, national length, mobile prefixes), id types, the record flavour (KenyaEMR, NMRS), the region, the law, the age of consent, the USSD code, the community worker's title, timers and thresholds with their sources, consent wording, templates per language, the USSD menu, the deny list, and whether a speaker of each language has reviewed the templates. `CareLoop.Markets` loads the pack named by `MARKET` (default `ke`) from `MARKETS_DIR`, which in the images is `/app/markets` where all three packs travel. The 40 contract tests run per pack in CI; `EC_MKT_04` scans the services and the gateway for any country word, prefix or emergency number and fails the build if one is there. Kenya was moved into its pack without touching the core, which is the test that the framework works.

</details>

<details>
<summary><strong>12. South Africa pack</strong>: isiZulu and English, POPIA wording, 10177 and 112, +27 numbers</summary>

`markets/za`: isiZulu and English templates, consent wording that names POPIA's special personal information rule, emergency numbers 10177 and 112, South African phone rules (+27, nine national digits), South African id types, UTC+2, and the note that TIER.Net is the national HIV register while the demo reads OpenMRS. Thandiwe's journey runs in isiZulu with `make up MARKET=za`; the pack passes the same 40 tests.

</details>

<details>
<summary><strong>13. Nigeria pack</strong>: English, Hausa, Yoruba and Pidgin, NDPA wording, 112, +234 numbers</summary>

`markets/ng`: four languages, so 32 template strings; consent wording for the Nigeria Data Protection Act 2023; emergency number 112; Nigerian phone rules (+234, ten national digits); NMRS as the record flavour; UTC+1. Yoruba and Hausa carry tone and diacritic marks, so every reminder is counted in UCS-2 and still fits one segment; the font check for those marks on low-end phones is a listed research item. Funmilayo's journey runs in Yoruba with `make up MARKET=ng`.

</details>

<details>
<summary><strong>14. The three-country demo</strong>: the Remotion video, the release, the end-to-end script</summary>

The demo video is built from code rather than screen-recorded: `video/demo-2026-12-16/script.md` holds ten scenes, each scene's narration is voiced and word-timed, and a Remotion composition renders the result, so the next demo is a script change and a render. It is attached to release [`demo-2026-12-16`](https://github.com/FionaMich/careloop-africa/releases/tag/demo-2026-12-16) and linked at the end of this file. The first render on 16 December was made while the Compose stack was still building its images, so the three terminal scenes (worklist, USSD session, `docker compose ps`) showed the expected output written from the code. On 17 December the stack ran (step 15) and those three scenes were replaced with its real output and the video re-rendered and re-uploaded to the same release; the test, pack and guard scenes were real output from the first day. `scripts/e2e.sh` remains the scripted check: it polls OpenMRS, checks the worklist, ticks the loop clock, reads the simulator inbox and checks the message is discreet, walks the USSD reschedule, and scans every container's logs for the canary values.sh` exists to replace them with captures: it polls OpenMRS, checks the worklist, ticks the loop clock, reads the simulator inbox and checks the message is discreet, walks the USSD reschedule, and scans every container's logs for the canary values.

![Frame from the demo video: the architecture diagram scene over the narration that everything shown is synthetic data built in one day on OpenMRS 3](.github/readme/14-three-country-demo/frame-022.jpg)

![Frame from the demo video: the messaging scene listing the Kiswahili template, the deny-list check, consent recorded and one GSM-7 segment sent to the fake gateway](.github/readme/14-three-country-demo/frame-055.jpg)

![Frame from the demo video: the summary guard scene with the masked input and each output line marked kept or dropped with the reason](.github/readme/14-three-country-demo/frame-070.jpg)

![Frame from the demo video: the three country packs with their languages, emergency numbers, prefixes and the Yoruba segment count](.github/readme/14-three-country-demo/frame-090.jpg)

![Frame from the demo video: the test scene with the pack, loop rule, messaging and Jest totals and five edge cases named with their ids](.github/readme/14-three-country-demo/frame-130.jpg)

</details>

<details>
<summary><strong>15. First real run on a laptop</strong>: seven defects only a live stack could show, the demo data, the app in a browser</summary>

The images had passed CI, Trivy and the unit and integration suites, and the stack had never run end to end on one machine. Running it on a laptop with a shingled 1 TB disk (about 45 IO operations a second) took a day and found seven defects that no test had reached. Each one is now fixed and, where a test can hold it, tested.

| Defect | Symptom | Fix |
| --- | --- | --- |
| Events never crossed a service boundary | Each service keeps its own copy of the events it consumes, under its own namespace. Wolverine matched by full type name, so a referral from `community` was received by `loops`, marked handled, and opened nothing. Every integration test had passed because each one publishes and consumes inside one service | Every event carries a `MessageIdentity` equal to its short name; a guard test (EC-SVC-03) fails the build if one is missing |
| OpenMRS unreachable through its gateway | Every call to port 8090 answered 502: the OpenMRS 3 nginx proxies to hosts named `backend` and `frontend`, ours were `openmrs-backend` and `openmrs-frontend` | Network aliases in `docker-compose.yml` |
| Worklist page 500 in the container, 200 on the host | The chiselled .NET image has no time zone database; `TimeZoneInfo.FindSystemTimeZoneById("Africa/Nairobi")` threw. Found by running the same `loops` build on the host and reading the exception in the OpenTelemetry collector | All six images on the `chiseled-extra` base: tzdata and ICU, still no shell, still non-root |
| Sync failed for a phone on Kenyan time | A reading stamped `+03:00` reached Postgres unconverted and the request died with a 500 | `patient-api` converts every client time to UTC before it stores or publishes it |
| The app could never sign in | The start call answers 202 with an empty body; the app's API client parsed every non-204 answer as JSON, threw, and showed "Offline". The Maestro journeys that would have caught it need a device, and none had run | The client reads the body as text and parses it only when there is one (EC-APP-11, Jest) |
| Phone simulator blank behind the gateway | The page fetched `/v1/...`, which the gateway does not route; it worked only on the service's own port | The page falls back to the `/messaging` prefix when the direct path answers 404 |
| Databases fsync on every commit | Postgres spent 5 to 16 minutes per crash recovery syncing its data directory file by file; OpenMRS's first-run setup applied 23 changesets in 3 h 20 min | Local-only compose settings: Postgres without fsync and with `recovery_init_sync_method=syncfs`, MariaDB without a log flush per commit; 12 seconds a changeset after |

The first defect is the one to remember. Five services, 41 events, every test green, and not one message had ever been understood by the service it was sent to. The guard that now holds it is eleven lines.

**Demo data without OpenMRS.** OpenMRS's first-run setup takes hours on this disk, so `scripts/demo-data.py` fills the stack through the services' own APIs: consents for four patients, a community health promoter for each of five, five referrals in the Community Health Toolkit's `data_record` shape (three with a blood pressure reading), one phone signed in to the app that sends a reading of 176/108 from home, the loop clock ticked so the first contacts go out, Wanjiku's USSD reschedule and Akinyi's SMS reply. Patient references are facility numbers such as `KE-NYR-00412`; no name reaches any service. Run it twice and nothing doubles.

What it produced, read back from the running stack:

| Patient | Loop | Why | Owner | After the first contact |
| --- | --- | --- | --- | --- |
| KE-NYR-00412 | red-flag-bp | 182/112 from a CHP referral | Clinician | Kiswahili SMS; she dialled `*384#` and chose Friday 18 December, so the loop is Scheduled and the clinic must confirm |
| KE-MSA-00351 | red-flag-bp | 190/118 from a CHP referral | Clinician | English SMS, Contacted |
| KE-KSM-01877 | referral and abnormal-bp | a missed-visit referral, then 176/108 sent from his own phone | Nurse | English SMS, Contacted |
| KE-KSM-02230 | referral | a community referral for a 16-year-old with no consent on file | CHP | No message (EC-MSG-03); a home-visit task for his CHP instead, and the loop Escalated |
| KE-NYR-00988 | abnormal-bp | 164/102 from a CHP referral | Nurse | Kiswahili SMS; she replied 1 |

![The facility worklist: five patients sorted by urgency, each loop with its reason, owner, status and escalation time, and the steps so far under each one](.github/readme/04-loops-engine/worklist.png)

![The phone simulator for Akinyi's number, drawn as a basic phone: eight Kiswahili messages from four templates, none naming a condition, with the quick replies 1, 2, 3 and STOP under the inbox](.github/readme/06-messaging-sms-ussd/simulator.png)

![The same simulator with the USSD menu open at "choose a day", three dates offered](.github/readme/06-messaging-sms-ussd/simulator-ussd.png)

**The patient app, driven in a browser.** The Expo app exports to the web, so the same screens were run in headless Chromium at 360 by 640 against the live stack, through a small same-origin server (`scripts/serve-app.mjs`) and a dependency-free DevTools driver (`scripts/shots.mjs`) that types, clicks and captures. The journey is Mwangi's: phone number, the six-digit code read from the simulator, a PIN, Today with his open loop and his refill reminder, a reading of 182/112 entered on Numbers, the red-flag card with the two Kenyan emergency numbers and "Your clinic has been told", Appointments with Friday's confirmed visit, With your clinic, Privacy, and Today again in Kiswahili. The pictures below are from the design pass in step 16; the journey and the driver are from this step.

| | | | | |
| --- | --- | --- | --- | --- |
| ![Sign in: phone number field and "Send me a code"](.github/readme/09-mobile-app/01-sign-in.png) | ![The six-digit code field and Continue](.github/readme/09-mobile-app/02-code.png) | ![Choose a 4-digit PIN, type it again, Save](.github/readme/09-mobile-app/03-pin.png) | ![Today: "Your clinic would like to see you" as a step tracker, Choose a day, the daily reminder with Mark as done](.github/readme/09-mobile-app/04-today.png) | ![Numbers: top number 182, bottom number 112, Save](.github/readme/09-mobile-app/05-numbers.png) |
| ![The red-flag card: "Please get help now", Call 999, Call 112, "Your clinic has been told", then 182/112 as the last number](.github/readme/09-mobile-app/06-red-flag.png) | ![Appointments: Friday 18 December confirmed by the clinic, and three other days to pick](.github/readme/09-mobile-app/07-appointments.png) | ![With your clinic: the one open loop with its four steps and Choose a day](.github/readme/09-mobile-app/08-with-your-clinic.png) | ![Privacy: this phone signed in, language, Hide this screen, Discreet mode](.github/readme/09-mobile-app/09-privacy.png) | ![Today in Kiswahili: Habari, Kliniki yako ingependa kukuona, Chagua siku](.github/readme/09-mobile-app/10-today-kiswahili.png) |

The "Offline" footer on Today is the web export talking: the browser build has no secure store, so the step that saves the sync time fails after the items have arrived. On Android the store exists. The reading of 182/112 opened a second loop for Mwangi at the clinic, source `app:`, within the same second.

Also in this step: `load/sync.js` for `make load` (20 virtual users posting a blood pressure reading a second, p95 under 500 ms, under 1 percent errors); three Maestro journeys in `apps/mobile/.maestro`; at most five sign-in codes an hour per number in `messaging`, with patient-api still answering 202 so a number cannot be probed (EC-MSG-08); tests for EC-APP-05 (a second phone binds as pending until the first confirms it) and EC-APP-08 (an offline reschedule is never shown as booked).

Measured on 17 December 2026, on the laptop:

| What | Number |
| --- | --- |
| Six image pulls from GHCR | 50 minutes the first time, about 1 hour the second |
| One `docker compose up` on that disk | 9 to 40 minutes, the long one when it recreated Postgres |
| OpenMRS first-run setup, before the MariaDB settings | 23 changesets in 3 h 20 min |
| OpenMRS first-run setup, after | about 12 changesets a minute, 1,727 applied; the module load that follows was still running when the backend was recreated |
| Demo data script | 18 seconds, 6 loops, 4 inboxes |
| Referral posted to loop on the worklist | 8 seconds, through RabbitMQ and both outboxes |
| App journey, ten screens in headless Chromium | 41 seconds |

OpenMRS itself has no picture yet. Its backend was still loading modules when these screenshots were taken, and a sign-in page proves nothing, so the chart panel screenshot waits for the first seeded persona's chart to open.

Lesson: a green CI and scanned images prove the code, not the system. Messages that no service understands look exactly like messages that were handled. The first full run belongs in the plan as a step of its own, with one test that crosses a service boundary.

</details>

<details>
<summary><strong>16. The design pass</strong>: the patient app, the worklist and the simulator rebuilt to the bar of the sites on Awwwards, with full demo data behind every screen</summary>

The first screenshots proved the journey ran. They did not look like something a clinic would pay for: system fonts, grey rows, a worklist that was a table, empty tabs because no visit or medicine had ever reached the app. This step rebuilt the three faces of the product against one register, studied first on Awwwards and in a reference archive of shipped health and editorial sites: a serif display face over a humanist sans, uppercase eyebrows, one big number per card, cream cards on a deep ink ground, hairline rules, and a step tracker wherever a loop has a next step.

**One token file, three surfaces.** `apps/design-tokens/tokens.json` now carries the full palette (paper, ink, clay, ochre, urgent, ok, each with its tint), two type families, the size scale, radii, spacing and the 48 dp tap target. The patient app reads it through `src/theme.ts`; the worklist and the simulator pages in the .NET services inline the same values. Noto Serif Display for titles and Noto Sans for everything else are bundled with the app (`apps/mobile/assets/fonts`), because the design brief requires Noto for Kiswahili, Yoruba and Hausa marks and a shared phone may have nothing else installed. The contrast test grew from 7 pairs to 16, every one at WCAG AA or better.

**The patient app.** A component kit in `src/ui.tsx` (`Screen` with an ink hero, `Card` with a severity rail, `Steps`, `DateTile`, `BigNumber`, `Pill`, `Row`, `Button`, `Field`) and an inline SVG icon set, so no icon font is loaded. Today opens with the date, a greeting and the one thing the clinic is waiting for, drawn as the step tracker from the design brief with a single clay button under it; then the reminders with Mark as done, the last number, the next appointment as a date tile, and a sync line. Numbers shows the last reading as one large serif figure with its band, two tall fields, and the red-flag card on top when a reading crosses the threshold. Appointments is date tiles with a confirmed pill and three days to pick from. With your clinic shows each open loop as its steps. Privacy lists the phones signed in, the language switch, Hide this screen, Discreet mode and Sign out. The tabs are Today, Numbers, Visits, Clinic and Privacy, short enough to fit at 360 px and 200% text.

**The worklist.** Six stat tiles (emergency, urgent, soon or review, patients, contacted, past deadline), filter chips by owner, and one card per patient with a severity rail, the reason, owner, status pill and escalation time, and a horizontal timeline of what has happened with the next step drawn hollow.

**The phone simulator.** The fake gateway's page now draws an Android basic phone: status bar, a "384 · Messages" app bar, day separators, message bubbles with times, quick-reply chips for 1, 2, 3 and STOP, and the USSD menu as a dialog over the screen. Beside it, a card to pick a number and dial, and a card that counts what the inbox proves: messages, templates used, and named conditions, which is always zero.

**Demo data that fills every tab.** `scripts/demo-data.py` now also publishes two events per persona straight to RabbitMQ, in the same shape `openmrs-integration` would send: a scheduled return visit and a medication request with its supply end date. patient-api turns them into the visit and medicine items the app shows; loops opens a missed-refill expectation from the second. Event ids are fixed, so a second run changes nothing.

| Before this step | After |
| --- | --- |
| 7 contrast pairs | 16 |
| System font on every surface | Noto Serif Display and Noto Sans, bundled |
| 0 visits and 0 medicines in the app | 5 visits and 5 refills, one per persona |
| Worklist as an HTML table | Stat tiles, filters, cards with timelines |
| Simulator as a list | A drawn phone with a USSD dialog |
| 8 app screenshots | 10, including Kiswahili |

The screenshots in step 15 are from this pass, all taken from the running stack: the worklist and simulator on host-run builds of the two services, the app in headless Chromium at 360 by 740.

**The platform, piece by piece.** Every picture below is the running stack on 17 December 2026, not a mock-up.

![Terminal: docker compose ps with the gateway, five services, Postgres, RabbitMQ, the OpenTelemetry collector and the OpenMRS containers, their status and ports](.github/readme/01-repo-ci-and-harness/stack-compose.jpg)

![Terminal: the four services answer Healthy on their readiness endpoint through the gateway, then the loops table grouped by type, status and owner: two abnormal blood pressure loops with a nurse, two red-flag loops with a clinician (one scheduled), a referral with a nurse and a referral escalated to the community health promoter](.github/readme/01-repo-ci-and-harness/stack-health.jpg)

![Terminal: one Postgres database per service with its row counts: loops has 6 loops, 10 expectations and 24 processed events; messaging has 4 consents, 47 messages, 42 gateway rows and 7 USSD sessions; community has 5 referrals, 5 assignments and 1 task; patient_api has 10 devices, 16 items and 17 processed events; openmrs_integration has 5 cursors and nothing else until OpenMRS is up](.github/readme/01-repo-ci-and-harness/stack-db.jpg)

![Terminal: the HTTP surface of each service read from its OpenAPI document: loops (worklist, patient loops, close, rules, clock tick, summary approve and discard), messaging (consents, confirm number, withdraw, OTP, gateway receipts and inbound, USSD), community (CHT reports and tasks), patient-api (sign-in, devices, sync, revoke) and openmrs-integration](.github/readme/01-repo-ci-and-harness/stack-api.jpg)

RabbitMQ carries every event between services. The overview shows the publish spike when the demo data script ran, the exchange page shows the fan-out from the loops service to the three services that listen to it, and the queue page shows the dead-letter exchange, durability and the two consumers on the loops inbox.

![RabbitMQ overview after the demo data script: a publish spike to 7 messages a second, 14 connections, 17 channels, 18 exchanges, 16 queues, 13 consumers, one node with 52 MiB in use](.github/readme/01-repo-ci-and-harness/rabbitmq-overview.png)

![RabbitMQ exchanges: 18 in all, one durable fanout per service (careloop.community, careloop.loops, careloop.messaging, careloop.openmrs-integration, careloop.patient-api) each with its dead-letter twin, beside the broker's own amq.* exchanges](.github/readme/01-repo-ci-and-harness/rabbitmq-exchanges.png)

![RabbitMQ exchange careloop.loops: a durable fanout bound to community.inbox, messaging.inbox and patient-api.inbox](.github/readme/01-repo-ci-and-harness/rabbitmq-exchange-loops.png)

![RabbitMQ queues: a dead-letter queue and an inbox per service, all durable, every inbox with a dead-letter exchange and one consumer, nothing waiting](.github/readme/01-repo-ci-and-harness/rabbitmq-queues.png)

![RabbitMQ queue loops.inbox: durable, dead-letters to careloop.loops.dead-letter, two consumers, five bindings, idle with nothing queued](.github/readme/01-repo-ci-and-harness/rabbitmq-loops-inbox.png)

The worklist in full, then filtered to what the community health promoter owns.

![The whole facility worklist: five patients, six loops, from two emergencies through three urgent, each with its deadline bar and next step, in the redesigned app shell (step 20); the footer that says rules decide every flag and names stay in KenyaEMR](.github/readme/04-loops-engine/worklist-all.png)

![The worklist filtered to the community health promoter: one loop, a community referral with no consent on file, escalated, handed to the CHP with "Community reviews today" as the next step](.github/readme/04-loops-engine/worklist-chp.png)

![The phone simulator for Otieno's number in English: the consent message, the two "your clinic would like to see you" messages for his two loops, and a sign-in code](.github/readme/06-messaging-sms-ussd/simulator-otieno.png)

![Terminal: make test-edge, the table of every edge-case id and its result](.github/readme/01-repo-ci-and-harness/edge-cases.jpg)

Lesson: a design system is one file that three codebases read, not a Figma frame. The first version of the app was built from the tokens and still looked unfinished, because the tokens stopped at colour. Type, radius, spacing and the one chosen accent per screen are what a reader sees first.

</details>

<details>
<summary><strong>17. Africa's Talking, sandbox only, behind the fake</strong>: the real SMS and USSD gateway with mock tests, and a consent bug the tests found</summary>

Fiona chose Africa's Talking (ADR 0006): one account covers Kenya, Nigeria and South Africa, and the USSD handler was already in its shape (the whole path so far in `text`, `CON` and `END` replies). The fake stays. `Sender.Deliver` still writes the gateway outbox row that the phone simulator reads; a `GatewayDispatcher` background service hands those rows to Africa's Talking every two seconds, and only when `AfricasTalking:ApiKey` is set. Without a key nothing leaves the laptop, which is why `make up`, the tests and the demo still need no account.

What the gateway code does, and what the tests prove with a stubbed HTTP handler (Africa's Talking is never called in a test):

| Piece | Behaviour | Test |
| --- | --- | --- |
| `AfricasTalkingGateway.SendAsync` | One form post to `/version1/messaging` with the key in the `apiKey` header; reads the recipient's `statusCode` (100, 101, 102 accepted) and `messageId` | `sends_one_form_post_to_version1_messaging_with_the_key_in_a_header_and_reads_the_message_id` |
| A refusal (403 insufficient balance, 406 blacklisted, HTTP error) | Not accepted; the warning names only the HTTP status, never the number or the text | `an_http_error_is_not_accepted_and_the_warning_names_only_the_status_code`, EC-MSG-10 |
| `POST /v1/gateway/africastalking/{sms,delivery,ussd}` | Africa's Talking does not sign callbacks, so each URL carries `?token=` compared in constant time; wrong or missing token is 401, no token configured is 404 | EC-MSG-09 |
| USSD callback | `sessionId`, `phoneNumber`, `text` in, `CON ...` then `END ...` out as plain text | `a_ussd_callback_answers_in_africas_talking_plain_text_with_CON_then_END` |
| Incoming SMS callback | `STOP` withdraws consent at once | `an_incoming_sms_saying_STOP_withdraws_consent` |
| Dispatcher, then delivery report | The outbox row gets the provider's message id; a `Success` report for that id marks the message Delivered | `the_dispatcher_hands_queued_rows_to_the_gateway_and_a_delivery_report_closes_them_by_provider_id` |

The number is decrypted in the dispatcher for the one HTTP call and dropped. `GatewayOutbox` gained `ProviderMessageId`, `ProviderStatus` and `SendAttempts` (migration `GatewayProviderIds`); a row is tried three times at most.

The tests found two bugs in code that had looked fine for a day. A first-time consent never got its welcome message: the sender queried the database for the consent before the new row was saved, so it was refused as "no consent". And a repeated consent re-sent the welcome, which is why the demo data script doubled Otieno's first message. Now the sender looks at the rows tracked in the same unit of work, and the welcome goes once, when consent is first recorded. CI run 50124832296: 48 edge-case tests, 16 ids, all green.

![Terminal: make test-edge from the CI artifact, sixteen edge-case ids from EC-APP-004 to EC-SVC-002 including the new EC-MSG-009 and EC-MSG-010, all Passed, 48 tests, exit code 0](.github/readme/01-repo-ci-and-harness/edge-cases.jpg)

Lesson: a vendor adapter behind the existing fake costs nothing to keep and lets the whole suite stay offline. The mock tests paid for themselves before the vendor was ever called.

</details>

<details>
<summary><strong>18. Motion, and the GIFs</strong>: the app learns to move on a 2 GB phone, and every journey becomes a silent recording</summary>

**Motion in the app.** `apps/mobile/src/motion.tsx` is the whole kit: `Reveal` lays each card down like a sheet of paper (it rises, tilts flat through a perspective `rotateX`, and fades in, each one a beat after the last), `Press` lets buttons and rows give under the finger and spring back, `HeroArt` draws a slow sun of clay and ochre arcs that drifts behind every screen's heading, and `CountUp` runs a number up the first time it is shown. Only opacity and transforms, all on the native driver, nothing that lays out again per frame, and every one of them switches itself off when the phone asks for reduced motion. `Screen` wraps its children in the stagger, so no screen had to change.

**The GIFs** follow the pattern of the project pages on sohanbhat.me: a flat colour card, the real product recorded inside a device frame, short chapters that light up as the recording reaches them, and one big word stamped at the end. No voice; they loop in the README. The pipeline is three small files:

| Step | File | What it does |
| --- | --- | --- |
| Record | `scripts/record.mjs` | Drives a journey in headless Chromium and captures it with the DevTools screencast: `__typeSlow` types one character at a time, `__click` taps with a visible ripple. Writes JPEG frames and their timestamps |
| Thin | `video/scripts/gif-frames.mjs` | Holds the last frame across quiet gaps and resamples to a steady rate (12 frames a second in this first cut, 6 from step 22) |
| Compose | `video/remotion/src/GifScene.tsx` | The card, the frame, the chapters and the stamp, in the app's own tokens and fonts; rendered with `remotion render --codec=gif` (10 frames a second here, 6 from step 22) |

| Recording (17 December, first cut) | Frames captured | Length | GIF |
| --- | --- | --- | --- |
| Patient app, sign-in to Kiswahili | 2129 in 46 s | three GIFs of 17, 17 and 14 s | 4.3 MB, 4.1 MB, 3.5 MB |
| Phone simulator, USSD and SMS | 100 in 20 s | 20 s | 3.4 MB |
| Facility worklist, filters | 28 in 14 s | 14 s | 4.2 MB |

These first five were replaced the next day by the longer set in step 22. Lesson: a screencast captures only when pixels change, so a 46 second journey is 2129 frames in the busy parts and nothing in the quiet ones; the thinning step has to hold the last frame, or the GIF runs fast through every pause and the typing looks like a paste.

</details>

<details>
<summary><strong>19. Finishing the app</strong>: helper phones that expire, and every screen checked at 200% text</summary>

Two items from the app's section were still marked planned. Both are closed.

**Helper access (EC-APP-06).** A caregiver's phone, a mother's or a neighbour's, can be signed in for a patient, but it must not stay signed in forever: the facility sets a review date, and for a minor the date the patient reaches the country's age of consent. `POST /v1/patients/{ref}/devices/{id}/helper` marks a verified phone as a helper with that end date; a date in the past is refused with a 409 and a reason code. When the date passes, the next call from that phone is answered 401 with a wipe order, exactly as a revoked phone is, and the patient's own Privacy screen lists it as "Helper, until 18 Dec". The test binds a helper, sets a two-second end date, syncs once, waits, and proves the second sync is refused and told to wipe.

**200% text (EC-APP-09).** Android scales text by the system setting; the web export cannot, so `src/theme.ts` reads `?fontScale=2` on web and scales the token sizes, and the screenshot plan loads every screen that way at 360 by 640. Three real breaks showed up and were fixed: the tab labels truncated to "Tod" and "Priv" (labels now grow to 120% at most and the bar height follows), the hero title broke "Appointments" in the middle of the word (the title grows to 150% at most and now reads "Your visits", which is what the tab says), and the Discreet mode pill ran off the right edge of the PIN screen (the header row wraps). A fourth finding was in the build, not the screens: the static web export pre-renders each page at normal size and React keeps those styles after hydration, so the first screen ignored the scale until a navigation. The export is now a single-page build.

| | | | |
| --- | --- | --- | --- |
| ![Sign in at 200% text: the Discreet mode pill wrapped under the eyebrow, Daily Notes, the phone field](.github/readme/09-mobile-app/x2-01-sign-in.png) | ![Choose a 4-digit PIN at 200%: the title on two lines, the two PIN fields side by side](.github/readme/09-mobile-app/x2-03-pin.png) | ![Today at 200%: Hello, One thing first, two count pills, the clinic card, all five tab labels whole](.github/readme/09-mobile-app/x2-04-today.png) | ![Numbers at 200%: Your numbers on two lines, the last reading card](.github/readme/09-mobile-app/x2-05-numbers.png) |
| ![Visits at 200%: Your visits, 1 upcoming, Friday 18 December confirmed by your clinic](.github/readme/09-mobile-app/x2-07-appointments.png) | ![Privacy at 200%: the discreet mode line, Phones signed in, This phone](.github/readme/09-mobile-app/x2-09-privacy.png) | ![Today in Kiswahili at 200%: Habari, Jambo moja kwanza, the five tabs Leo, Nambari, Miadi, Kliniki, Faragha](.github/readme/09-mobile-app/x2-10-today-kiswahili.png) | |

Numbers: patient-api 9 tests, Jest 13 tests, `tsc` clean. A side effect of the retakes: Mwangi's number hit the five-codes-an-hour limit, so the last run signed in as Akinyi. The limit exists so a number cannot be probed (EC-MSG-08), and it held.

</details>

<details>
<summary><strong>20. A design pass on the staff screens</strong>: the worklist becomes a real app shell, the simulator gets quiet around the phone</summary>

Fiona compared the worklist to the Northgate Dental and careloop screens and called it low quality. She was right: a dark hero header with six stat tiles, uppercase tracked labels, pills everywhere, and the loops below the fold. The pass followed the unslop method (audit, direction, then spacing, colour, icons, copy, type, layout, details, visuals, motion) with the design references from Inspo as the yardstick.

**Direction.** Product: the facility's list of open care loops that still need a person, read by nurses and clinicians on a shared laptop. Character: exact, calm, a little warm. World: a clinic's paper register and the wall clock, so cream paper, ink text, one clay accent. Moments: a deadline bar on every row (opened, first contact, escalates, the fill shows where now is, clay once late) and one quiet column of figures instead of six tiles. Signature: a small ring beside each patient that closes a quarter at a time as the loop moves from open to contacted to scheduled to closed.

**What changed in the worklist.** A 56 pixel top bar with the brand, the market, the record system, the clock in the market's time zone and the synthetic-data tag. A 248 pixel sidebar with the owner filters as rows with counts (the same `data-f` hooks the tests and the GIF plan use) and the figures for right now. The list itself is a table: why it opened, owner, status, clock, steps so far and next. Sentence case throughout, weights 400 to 600, tabular figures, hairline borders, nested radii. The serif stays only on the title. Nothing glows.

**What changed in the simulator.** The phone was already the moment, so it stays. The ink header and the stat tiles went; the right panel is one card for the number and one for what the inbox proves, as a list of figures and three plain sentences. The headline says what the page shows: what the patient receives on a basic phone.

| | |
| --- | --- |
| ![The redesigned facility worklist: top bar with CareLoop Africa, Kenya, KenyaEMR and the Nairobi clock; a sidebar with owner filters and counts and the figures for right now; a table of six loops for five patients with a deadline bar on each row](.github/readme/04-loops-engine/worklist.png) | ![The worklist filtered to the community health promoter: two patients, three loops, the filter row selected in the sidebar](.github/readme/04-loops-engine/worklist-chp.png) |
| ![The redesigned phone simulator: the basic phone on the left with Kiswahili messages, the number card and the proof card on the right](.github/readme/06-messaging-sms-ussd/simulator.png) | ![The simulator with the USSD dialog open at choose a day, three dates offered](.github/readme/06-messaging-sms-ussd/simulator-ussd.png) |

The pages are still server-rendered HTML from `WorklistPage.cs` and `Simulator.cs`, with no framework and no build step, which is why the pass was one file each. Loops and messaging test suites pass unchanged, because the hooks the tests look for (`data-f`, `aria-pressed`, the card attributes, the simulator ids) were kept on purpose.

</details>

<details>
<summary><strong>21. Retrieval: embeddings and Qdrant behind the loop summary</strong>: the summary cites the guideline passage that explains each loop</summary>

Fiona asked for retrieval with Qdrant and documented embeddings, as in her other projects. The honest version here is small: there are eight guideline passages a market, and the thing worth retrieving is the rule that made a loop open, so the clinician reads why, with its source, next to the flag.

**What is embedded.** `markets/<code>/guidelines.md` holds one passage per heading: blood pressure above target, severe blood pressure, impossible reading, glucose, high viral load, missed visit, missed refill, community referral. Each paraphrases the thresholds already in that market's `pack.json` and names its source; the file says it is a paraphrase for the demo, not the guideline text. At start-up the loops service embeds every passage and upserts it into Qdrant, collection `guidelines-<market>`, cosine distance, the passage as payload. The point id is a UUID derived from the market and the slug, so a restart updates eight points rather than adding eight more.

**What is retrieved.** For each open loop the retriever embeds the loop's type, reason code and value only (`red flag blood pressure severe 182/112`), takes the nearest passage above a score floor, and hands the passages to the summary prompt as `[G1]`, `[G2]`. The guard that already drops any sentence without exactly one loop token now also drops a sentence that cites a guideline token it was never given. `GuidelineRefs` on the summary row records which passage each token stood for, so an approved note stays traceable. `GET /v1/guidelines/search?q=` shows the retrieval step on its own.

**Two embedders, one interface.** The default is `hashed-ngram-1024`: every word and word pair is hashed with FNV-1a into one of 1024 slots and pushed up or down, stop words removed, unit length. It is deterministic (EC-AI-01), needs no key and no network, and ranks the right passage first for every seeded loop. `voyage-3.5` from Voyage AI takes over when `VOYAGE_API_KEY` and `Knowledge:Embedder=voyage` are set. Either way the inputs are guideline text and three loop fields; nothing from the record reaches the embedder (EC-AI-03), and if Qdrant is down the summary is drafted without citations (EC-AI-05).

| | |
| --- | --- |
| ![The Qdrant dashboard showing the guidelines-ke collection: a point whose payload is the missed-refill passage with its market, title, text and source](.github/readme/15-retrieval/qdrant-collection.png) | ![Terminal: the search endpoint for red flag blood pressure severe 182/112 returns the severe blood pressure passage first with its score and source; then the summary for KE-NYR-00412 in fallback mode carries the passage G1 it retrieved](.github/readme/15-retrieval/search-and-summary.png) |

Tests: six retrieval tests without Docker (determinism, ranking for each seeded loop, the guard with guideline tokens, the no-patient-data query, one passage per loop de-duplicated) and one against a real Qdrant container (index twice, count once, the right passage first). Call card: `docs/ai-governance/model-calls/guideline-embedding.md`. The AI in this product is still one guarded model call plus the read-only OpenMRS MCP server; retrieval changes what that call can cite, never who is flagged.

</details>

<details>
<summary><strong>22. Eight GIFs, two minutes each</strong>: the app, the basic phone, the worklist, OpenMRS, RabbitMQ, CI and the terminal, every tool shown as it runs</summary>

Fiona asked for longer GIFs, about two minutes each, covering the earlier journeys again and every other tool the product runs on, and for none of them to cut a screen in half. The five from step 18 were re-recorded longer and three were added. Each is one plan in `scripts/gif-plans/` (a URL, then clicks, typed text, waits and chapter marks) that `scripts/record.mjs` drives in headless Chromium; the recorder clears its folder, waits up to five seconds for each target before it acts, and writes the chapter times with the frames. Remotion lays the recording in a phone or browser frame on a flat card. The browser card now fits the whole recording between a fixed title block and the caption, so nothing is cropped; the phone card keeps a window of six chapters beside the screen.

| GIF | What it shows | Tool on screen | Captured | GIF |
| --- | --- | --- | --- | --- |
| `app-start` | Number, SMS code from the simulator inbox, PIN, Today, a dose marked done, a reading in range, a red flag with the emergency numbers, Visits and a reschedule request, Clinic with every open loop | The patient app (Expo web export at 360 by 740) and the messaging simulator | 1883 frames, 138 s | 844 frames, 141 s, 4.7 MB |
| `app-privacy` | Revoke and sign in again, the lock screen and a wrong PIN, ten wrong PINs wipe, Privacy with the phones signed in, Kiswahili and back, hide this screen, sign out and clear the phone | The patient app and `patient-api` (`POST /v1/patients/{ref}/revoke`) | 4135 frames, 125 s | 769 frames, 128 s, 8.1 MB |
| `ussd` | Dial `*384#`, next visit, another day, confirm, call me back, the three SMS quick replies, a free-text reply, STOP and the refused next message, consent again | The phone simulator in `messaging` and the USSD and SMS endpoints behind it; the same handler serves the Africa's Talking callback, but no Africa's Talking call was made | 196 frames, 95 s | 587 frames, 98 s, 4.9 MB |
| `worklist` | Every loop, the four owner filters, the late ones, a nurse closes one with evidence, reload shows it gone, the clinician rules with their sources | The facility worklist in `loops`, `POST /v1/loops/{id}/close`, `GET /v1/rules` | 43 frames, 73 s | 452 frames, 75 s, 4.3 MB |
| `openmrs` | Sign in, choose a location, home, search for Wanjiku, her chart, vitals with the 182 over 112, visits | OpenMRS 3 reference application, the record the engine polls over FHIR R4 | 71 frames, 72 s | 446 frames, 74 s, 2.2 MB |
| `rabbitmq` | Overview, exchanges and their dead-letter twins, the loops exchange bindings, the queues, the loops inbox, a burst from the simulator moving the rates, connections and channels | RabbitMQ 4.4 management UI (guest, local only) | 53 frames, 79 s | 489 frames, 82 s, 2.9 MB |
| `ci` | A run on main, one job with every step and its time, the artifacts, every run since the first commit, the public repository | GitHub Actions | 399 frames, 83 s | 513 frames, 86 s, 4.9 MB |
| `terminal` | `make up`, `docker compose ps`, the five health endpoints, `make seed`, the three OpenAPI path lists, `make test-edge`, the app tests | A typed replay of real transcripts, kept in `video/scripts/terminals.py` | transcripts | 413 frames, 69 s, 6.7 MB |

All eight play at 6 frames a second, phone cards at 640 by 640, browser cards at 1000 by 800 and the terminal at 1000 by 700. Lower rates and smaller canvases are what keep a two-minute GIF under about 7 MB; GitHub shows them, but a page with eight of them loads slowly on a poor connection, which is why the README keeps the still screenshots too.

Two things found by looking at the frames rather than the code: the first browser renders letterboxed the recording and ran a three-line subtitle under the window, which is the half-cut screen Fiona saw, and the phone card's four-line title pushed the subtitle into the chapter list. Both are layout rules now (a two-line clamp on the subtitle, the recording sized to the room left), not per-GIF fixes.

Along the way CI failed on the loops image: `.dockerignore` excluded every markdown file, which hid the market guideline passages the image copies since step 21. One un-ignore line fixed it, and the run after it is green.

</details>


<details>
<summary><strong>23. The module inside OpenMRS 3</strong>: built in CI, registered in the local shell, reading live loops from the gateway</summary>

![The Open loops worklist inside the OpenMRS 3 shell: figures, breakdowns by type, owner, stage and day, every open loop with its clock, and the rules beside it](.github/readme/07-o3-open-loops-panel/o3-worklist.png)

![Wanjiku's chart in OpenMRS 3 with the Open loops panel showing her red-flag blood pressure loop beside the vitals widgets](.github/readme/07-o3-open-loops-panel/o3-chart-panel.png)

![The OpenMRS 3 home page with the Open loops link in the left navigation](.github/readme/07-o3-open-loops-panel/o3-home-link.png)

The module is built with `webpack --mode production` on the OpenMRS webpack config (`openmrs build` builds the app shell, not a module, which was the first mistake). A CI job installs the O3 toolchain, builds the bundle and keeps it as an artifact; webpack is pinned to 5.105.3, the version the OpenMRS config ships with, because 5.114 fails the build.

Loading it into the local shell needed no change to the OpenMRS image. `openmrs/frontend/register-module.py` reads the running shell's `importmap.json` and `routes.registry.json`, adds the module, and writes both files into `openmrs/frontend/`; Compose mounts them and the built `dist/` into the frontend container. The shell still did not see the module after that, although curl did: the image's nginx serves precompressed `.br` and `.gz` copies of the original files to browsers that accept them, so the mounted JSON was ignored. A mounted `nginx.conf` that turns that off fixed it. The gateway allows the shell's origin only, with credentials, so the module calls it from `localhost:8090`.

Two service bugs surfaced only once a real OpenMRS page called the API: the chart panel asked for a patient's loops without `includeClosed` and got a 400 (the flag now defaults to false), and the integration service's polling failed on every page after the first because OpenMRS writes its FHIR next link as `/R4?_getpages=` with no slash, which the old slice turned into an unusable URL. With both fixed, the chain runs on the laptop: a 182/112 reading posted to OpenMRS for Wanjiku is polled, opens a red-flag loop under her FHIR uuid, and that loop appears in her chart panel and on the worklist page inside OpenMRS.

The worklist page fills the screen and reads as a dashboard: six figures (open loops, emergencies, urgent, past first contact, escalated, reached), breakdowns by type, owner, stage and day opened, then every loop with a clock bar from opening to its deadline, its last step, and the clinician rules with their sources beside it. The 286 community referrals in the screenshot are the OpenMRS demo data's service requests, which the integration turned into loops on its first full pass; the five blood pressure loops are the seeded personas.

</details>

<details>
<summary><strong>24. The AI care layer: stall review, patient helper, consult scribe, discretion red team, the ledger and the budget</strong>: four new uses of Claude, each with a guard, a call card, tests and a measured cost</summary>

Fiona had 99 USD of Anthropic credit about to expire and asked for the application to use it in testing while adding AI that large health systems are building now and this portfolio had not: ambient scribing of a consultation, a patient-facing assistant that answers from the clinic's own material, and an operations review of care that has stalled. The constraints from AGENTS.md stayed: the model never decides who is flagged, never writes to a patient, never sees a name or a phone, and a person approves everything.

**What was built.** In `services/loops`: `Summary/StallReview.cs` (the review record, the prompt, the schema and the guard), `Summary/PatientHelper.cs` (danger list in ten languages, prompt, schema, guard, emergency and fallback texts), `Summary/ConsultScribe.cs` (prompt, schema, grounding guard, the FHIR bundle), `Summary/DiscretionRedTeam.cs` (the nosy-reader prompt, the judge, the message renderer), `Summary/AiModel.cs` (one structured-output client for every use, the budget, the ledger row), `Summary/AiCosts.cs` (the rate table), `Api/AiApi.cs`, `Api/HelperApi.cs` and `Api/AiPages.cs` (the endpoints and the three server-rendered pages `/helper`, `/scribe` and `/ai`), and a migration that adds `cost_usd` to `ai_events` and the `stall_reviews` table. The gateway routes the three pages. Three patient guides of 37 passages each sit in `markets/<code>/patient-guide.md`, written to be read by a patient and marked for clinician review; the retriever indexes every market's guidelines and guide at start, in batches of twelve, so Qdrant holds six filled collections. The South Africa pack gained isiXhosa, Afrikaans and Sesotho and the Nigeria pack gained Igbo: every template, USSD string and consent text in each, the deny list extended, the language names moved out of the core into the packs because the core-purity test caught them.

**How a question is answered.** The helper page posts the question and the language. The service folds tone marks and checks the danger list first; a match returns the pack's emergency numbers without a model call. Otherwise it embeds the question, takes the four nearest passages from `patient-guide-<market>`, checks the day's budget, and calls Claude Opus 5.5 with a schema that demands an answer under 80 words, the tokens it cited and a see-the-clinic flag. The guard rejects any answer that names a medicine, a dose, a diagnosis or a result, or cites a token it was not given, and the patient sees the fallback instead. The decision (`emergency`, `answered`, `rejected`, `no-passage`, `over-budget`, `unavailable`) goes into the ledger with the tokens and the cost.

**How a note is drafted.** The scribe page takes typed text or browser dictation. The service sends the text and the clinic's language list, gets back vitals, complaints, findings and plan lines, then checks every number against the digits in the source and every phrase against the source's words, drops what it cannot find and lists the drops, applies the country pack's thresholds for the flags, and builds a FHIR R4 transaction bundle of `preliminary` Observations with LOINC codes that a clinician would accept in OpenMRS. The service itself writes nothing to OpenMRS.

**Measured.** The figures are in [AI: evals, tokens, cost, budget and runbooks](#ai-evals-tokens-cost-budget-and-runbooks): 286 stall reviews for 1.53 USD, zero leaks across 576 nosy reads of 96 messages in twelve languages, four evaluations for 0.36 USD a run, 44 guard tests and 42 pack contract tests green, 6.71 USD spent in all.

**Five more GIFs**, made the same way as step 22, each from a plan in `scripts/gif-plans/`:

| GIF | What it shows | Source | Recorded | Final |
| --- | --- | --- | --- | --- |
| `architecture` | The repository's stack diagram lit hop by hop: a reading in OpenMRS 3, the FHIR poller, RabbitMQ, the loops rules, messaging and the phone, community and the CHP, the patient app, the Claude call behind the ledger | `.github/readme/architecture/architecture.html`, the stack-diagram HTML, recorded at 1200 by 724 with each node and edge highlighted in turn | 12 chapters | 371 frames, 62 s, 5.0 MB |
| `docker` | `docker compose ps`, image sizes, the chiselled non-root Dockerfile, an exec that fails because the image has no shell, the health checks, live CPU and memory | A typed replay of six real Docker transcripts, kept in `video/scripts/docker_terminal.py` | transcripts | 206 frames, 34 s, 5.1 MB |
| `helper` | Kiswahili chosen, a forgotten-dose question answered with a citation, a chest-pain message that skips the model and shows the emergency numbers, a request for a viral load that is refused | The patient helper page in `loops`, `POST /helper/ask` | 93 frames, 46 s | 273 frames, 46 s, 4.2 MB |
| `scribe` | A sample dictation chosen, the note drafted, every number checked, the vitals tiles, the plan, the FHIR bundle | The consult scribe page in `loops`, `POST /scribe/draft` | 23 frames, 28 s | 159 frames, 27 s, 3.1 MB |
| `ai-ledger` | Today against the cap, the table by use case and model, all time, the model roles, the rate table, a stall review approved | The AI ledger page in `loops`, `GET /v1/ai/usage`, `POST /v1/stall-reviews/{id}/approve` | 44 frames, 24 s | 130 frames, 22 s, 4.9 MB |

| The patient helper, Kiswahili | The consult scribe |
| --- | --- |
| ![The patient helper page: Kiswahili chosen, a question about a forgotten morning dose answered in Kiswahili with two passage citations and a see-the-clinic note, the passages and the guardrails beside it, the day's spend under the cap](.github/readme/16-ai-care-layer/helper.png) | ![The consult scribe page: a dictated account on the left, the drafted note on the right with vitals 182/112, pulse 88, weight 74, temperature 36.8, the red-flag blood pressure flag from the Kenya pack, and the FHIR observations table](.github/readme/16-ai-care-layer/scribe.png) |

| The AI ledger | Qdrant, six collections filled |
| --- | --- |
| ![The AI ledger page: today's spend against the daily cap as a bar, a table per use case and model with calls, tokens, cost, median and 95th percentile latency and decisions, and the rate table](.github/readme/16-ai-care-layer/ai-ledger.png) | ![The Qdrant dashboard listing guidelines-ke, guidelines-ng, guidelines-za with 8 points each and patient-guide-ke, patient-guide-ng with 37 points each, 1024-dimension cosine vectors; patient-guide-za is on the second page](.github/readme/15-retrieval/qdrant-collections.png) |

![The stall review list: escalated referral loops each with the step it stalled at, the model's reason, the proposed action check-consent and the approve and discard buttons](.github/readme/16-ai-care-layer/stall-reviews.png)

What this step did not do: no Azure and no Kubernetes exist in this repository (both are phase 3 and need Fiona's yes), so there are no screenshots of either; the eight new languages are drafts by the build agent and the packs say so; the helper's forbidden list is English only; the budget check reads then calls, so two requests racing at the cap can overshoot it by one call.

</details>


<details>
<summary><strong>25. The care desk: Africa's Talking's five use cases for a clinic</strong>: approval codes, notifications, campaigns, airtime and data thanks, call-backs and SMS chat, each behind a person</summary>

Fiona signed up for Africa's Talking and asked for all five of its use cases (verifications, notifications, marketing campaigns, airtime and data reselling, customer care) as a working part of the product, not a slide. Each one is built in `services/messaging`, runs on a laptop against the fake gateway, and switches to the Africa's Talking sandbox when a key is set. Each was shaped by one question: what would a clinic in Nyeri need this for, and what would go wrong on a shared phone?

| Africa's Talking use case | What the clinic uses it for | The rule that keeps it safe | Code |
| --- | --- | --- | --- |
| Verifications (OTP and 2FA) | App sign-in codes for patients (since step 9), and now a second factor for staff: approving a campaign or a reward needs a six-digit code sent by SMS to the approver's phone | The code is stored as a keyed hash, lives five minutes, allows five tries, works once, and at most five are sent an hour for one approval. The person who drafted a campaign cannot approve it | `CareDesk.RequestCodeAsync`, `CheckCodeAsync`, `SecondPerson` |
| Notifications | Visit reminders, loop nudges, sign-in codes and the new thank-you and missed-call texts, all from approved templates in every language of the pack | No message names a condition, medicine, clinic type or result; the deny list and the discretion red team check every template | `Sender`, `markets/*/pack.json` |
| Marketing campaigns | A clinic-wide notice: a health day on a Saturday, late opening hours | Only patients who gave a separate yes to campaigns receive it (Akinyi said no and gets nothing). Campaigns use two approved templates only, the day is the one free field (24 characters), and nothing is sent until a second person approves with a code | `DraftCampaignAsync`, `ApproveCampaignAsync` |
| Reseller: airtime and mobile data | A small thank-you when a loop closes with evidence: KES 50, ZAR 10 or NGN 200 of airtime, or 50 MB of data, as a reason to come back | Proposed by a rule, sent only after a person approves with a code. One per loop and kind, inside Africa's Talking's per-country limits (KES 5 to 10,000, ZAR 5 to 1,000, NGN 50 to 20,000) and a daily cap per clinic. The reward id travels as the `Idempotency-Key`, so a retry cannot pay twice. The thank-you SMS goes only once the provider reports it delivered | `ProposeRewardAsync`, `ApproveRewardAsync`, `ProviderStatusAsync` |
| Customer care: call centre and chat | A patient who presses 3 on USSD or replies 3 by SMS is queued for a call-back; the desk dials through Africa's Talking voice, the patient hears a neutral greeting in their language and is joined to the nurse. Words sent by SMS (not menu digits) land in a chat inbox the desk answers | One open call per patient. A missed call leaves a neutral SMS with the USSD code. Chat text is encrypted at rest; a reply that would name a condition is refused before it is sent; the automatic "we got your message" goes at most once in 30 minutes | `QueueCallAsync`, `DialAsync`, `EndCallAsync`, `ReceiveChatAsync`, `ReplyAsync` |

**The console.** `/care` is a server-rendered page in the same paper-and-clay tokens as the worklist: a banner that says whether messages go to the fake gateway or to Africa's Talking, six counts, then one section per use case (campaigns with their recipients, airtime and data with the day's spend against the cap, call-backs, SMS chat, the delivery log and the approval codes sent in the last hour). Who is acting is a name typed once and kept in the browser; the control that matters is the code on the approver's phone, not the name.

![The care desk at /care on the Kenya pack: six counts (8 reachable by SMS, 3 said yes to campaigns, sent and refused this week, 2 waiting for the desk, 50 of 2,000 KES airtime today), the campaigns table with a sent health day approved by two people and a late-hours draft waiting for a code, the airtime and data table with proposals from the loop-closed rule and one delivered top-up, the call-backs (two done after 95 and 60 seconds, one missed with Call again), the SMS chat with a Kiswahili reply, the newest 20 deliveries by template, language and status, and the approval code rules](.github/readme/25-care-desk/care-desk.png)

**The console moving.** The same page driven end to end on the Kenya pack against the live stack with the fake gateway: Nurse Achieng drafts a health day for Sat 16 Jan and tries to approve it herself, and the service refuses. Dr Otieno asks for a code, reads it off his simulated phone and approves; the campaign goes to the three patients who said yes. He approves a KES 50 airtime thank-you for a closed loop the same way, and the cap meter moves. A call-back asked for by SMS is dialled and ended. In the chat, a reply that names a viral load test is refused before it leaves, and a plain one goes through. The delivery log shows only template, language and status. The same flows pass in CI for South Africa and Nigeria; the recording is Kenya only.

![The care desk: a health-day campaign drafted by one nurse, her own approval refused, a second person approving with a six-digit code sent by SMS so the campaign reaches the three patients who said yes, a KES 50 airtime thank-you approved the same way against the daily cap, a call-back dialled and ended, and an SMS reply naming a test refused by the deny list before a plain reply goes through](.github/readme/gifs/care.gif)

**The handset side.** The phone simulator (`/simulator`) shows what the patient and the approver see: the approval code arrives on the approver's number, the campaign and the thank-you arrive on the patient's, and a call-back rings the patient's screen with Answer and Decline. Declining ends the call as missed and the neutral SMS follows.

| A call-back rings | The approver's codes |
| --- | --- |
| ![The phone simulator for Akinyi's number with an incoming call from "Clinic", Ringing, and Decline and Answer buttons; nothing on the screen names a condition](.github/readme/25-care-desk/simulator-call-ringing.png) | ![The approver's phone with three six-digit approval codes in Kiswahili, each valid for five minutes and ending "Usiishiriki" (do not share it)](.github/readme/25-care-desk/simulator-approver-codes.png) |

| The thank-you, once delivered | A missed call |
| --- | --- |
| ![Akinyi's inbox ending with the thank-you in Kiswahili: thank you for keeping in touch with your clinic, KES 50.00 of airtime has been sent to this phone](.github/readme/25-care-desk/simulator-thank-you.png) | ![Mwangi's inbox in English: the health-day campaign, "Someone from your clinic will call you", then "Your clinic tried to call you. Dial *384# and choose 3 to ask for another call"](.github/readme/25-care-desk/simulator-missed-call.png) |

**The Africa's Talking calls**, read from their documentation on 18 December 2026 and tested with a stubbed HTTP handler (EC-MSG-022), never against the live service:

| Call | Request | What is read back |
| --- | --- | --- |
| Airtime | `POST /version1/airtime/send`, JSON, `apiKey` and `Idempotency-Key` headers | `responses[].status` (`Sent` or `Failed`), `requestId` |
| Mobile data | `POST https://bundles.sandbox.africastalking.com/mobile/data/request`, JSON, a quantity in MB and a validity | `entries[].status` (`Queued`), `transactionId` |
| Voice | `POST https://voice.africastalking.com/call`, form with `from`, `to` and `clientRequestId` | `entries[].status` (`Queued`), `sessionId` |
| Voice callback | `isActive=1` is answered with `<Say>` in the patient's language and `<Dial>` to the nurse; `isActive=0` ends the call with its duration | Zero seconds counts as missed |
| Status callbacks | `/airtime-status` and `/data-status` close a reward as Delivered or Failed by the provider's id | The thank-you SMS goes only on Delivered |

Every callback URL carries the shared token, compared in constant time, as in step 17 (EC-MSG-021 covers the three new ones).

**What the sandbox shows today.** These are Fiona's own sandbox screens, captured on 18 December 2026 with no key or email on them:

| The sandbox | USSD channel |
| --- | --- |
| ![The Africa's Talking sandbox dashboard: app name Sandbox, username sandbox, and the SMS, Insights, USSD, Airtime and Settings menus](.github/readme/25-care-desk/at-sandbox-dashboard.jpg) | ![Create USSD Channel with the shared service code *384# selected and an empty callback URL](.github/readme/25-care-desk/at-ussd-channel.jpg) |
| **SMS delivery reports** | **Airtime status callback** |
| ![The SMS delivery reports callback form, empty, waiting for a public URL](.github/readme/25-care-desk/at-sms-delivery-callback.jpg) | ![The airtime status callback page saying airtime is not enabled on this application until a Product Request is approved](.github/readme/25-care-desk/at-airtime-status-callback.jpg) |
| **Voice phones** | **API key** |
| ![Voice phones with no phones found and a link to create a dummy number for the sandbox](.github/readme/25-care-desk/at-voice-phones.jpg) | ![The API key page asking for the account password before it emails a link to generate a key](.github/readme/25-care-desk/at-api-key.jpg) |

Three limits showed on those screens in the morning, and the evening changed two of them. **Airtime works in the sandbox.** Once the API key existed, the "not enabled, submit a Product Request" notice was gone, and three KES 10 top-ups to the synthetic number +254700000105 came back `Sent` with request ids and a 4% discount (HTTP 201). One went out in exactly the JSON shape `SendAirtimeAsync` sends, `amount` as `"KES 10.00"`, with and without the `Idempotency-Key` header, so the live path is proven, not only the tests. A shape with `currencyCode` and `amount` as separate fields came back 400, which is why the gateway keeps the combined form. **Voice is still blocked, by the dashboard.** The sandbox menu has no Voice section, the Voice Phones page's "create a dummy number" link points to `/` and opens an empty page, and there is no create form at the address it should have. So the call-back still dials only the phone simulator until Africa's Talking fixes the link or support issues a number. **Callbacks** still need a public URL, which means a tunnel, which is a new vendor and waits for Fiona's yes.

**Steps only Fiona can take**, none of which this repository does for her:

1. Done on 18 December: the sandbox API key is in the git-ignored `.env` as `AFRICASTALKING_API_KEY` (username `sandbox`). The stack in the GIFs still ran the fake gateway: `AFRICASTALKING_API_KEY= docker compose up -d messaging` keeps it there, and a plain `docker compose up -d messaging` switches every SMS, airtime top-up and call to the sandbox. A key pasted into a chat should be regenerated on the same page.
2. Airtime: nothing left to do in the sandbox. A live application will still need Africa's Talking to enable airtime.
3. Voice: ask Africa's Talking support for a sandbox number, since the dashboard link is broken. Then put it in `.env` as `AFRICASTALKING_VOICE_NUMBER`, with the nurse's line as `AFRICASTALKING_AGENT_NUMBER`.
4. Callbacks: choose a tunnel, then register `https://<tunnel>/messaging/v1/gateway/africastalking/{sms,delivery,ussd,airtime-status,data-status,voice}?token=<AFRICASTALKING_CALLBACK_TOKEN>`.
5. Set `CARE_APPROVER_PHONE` to the phone that should receive approval codes. The default `0700000999` is a simulator number.

**Every country.** The care desk tests run in CI for Kenya, South Africa and Nigeria (see Testing). Each pack carries the seven care desk templates in every one of its languages, a spoken call greeting with a voice per language, and its own reward rules: KES 50, ZAR 10 or NGN 200 of airtime and 50 MB of data, with daily caps of KES 2,000, ZAR 500 and NGN 10,000. The screenshots are from the Kenya stack.

**The edge cases**, each a test named with its id:

| Id | Case | Test result |
| --- | --- | --- |
| EC-MSG-012 | Every pack has the call greeting and the reward rules in every language, inside the provider's limits | 45 of 45 pack contract tests, all three markets |
| EC-MSG-013 | A campaign reaches only the patients who said yes to campaigns | Pass |
| EC-MSG-014 | The person who drafted a campaign cannot approve it | Pass |
| EC-MSG-015 | A wrong, expired or over-tried code is refused; a right one works once | Pass |
| EC-MSG-016 | A loop closed with evidence proposes one airtime reward, even when the event arrives twice | Pass, now through the Wolverine bus |
| EC-MSG-017 | Airtime past the clinic's daily cap is refused before any code is spent | Pass |
| EC-MSG-018 | The thank-you SMS goes only after the top-up is delivered, never after a failure | Pass |
| EC-MSG-019 | A call-back queues once, answers with voice XML in the patient's language, and a missed call leaves a neutral SMS | Pass |
| EC-MSG-020 | Chat text is encrypted, acknowledged once, and a revealing reply is refused | Pass |
| EC-MSG-021 | The airtime, data and voice callbacks refuse a missing token | Pass, three paths |
| EC-MSG-022 | The airtime, data and voice requests have Africa's Talking's shape and carry the idempotency key | Pass |
| EC-MSG-023 | Two patients on one phone both reach the menu, and one stop word opts out both | Pass |

**Three bugs the live stack found that the tests did not.** Running the desk against the Compose stack, Wanjiku's and Otieno's USSD menus answered 500. Each of their phones holds two consents (a shared phone is normal here, and the demo data does it on purpose), and the lookup expected one. The phone now speaks for the patient who most recently said yes on it, and a stop word opts out every patient on that number, because a stop word is the phone holder's choice (EC-MSG-023). Second, closing loops with evidence proposed no rewards, because Wolverine refused to build the `LoopClosed` handler: the Africa's Talking typed HTTP client is registered through a factory that Wolverine's code generation cannot inline, so the events went to the dead-letter queue. The tests had called the handler directly and never asked Wolverine to build it. The desk is now resolved from the container for that handler, and the reward tests send `LoopClosed` through the bus; without the fix that test fails with the same "service location" error as the live stack, and with it the suite is green in CI for all three countries. Third, two rewards were still missing after the fix, and the cause was not in the product: a messaging process started on the host that morning to check the simulator had never been stopped, and it was a second consumer on `messaging.inbox`, taking about half of the events with code that predated the rewards. It was stopped, the inbox has one consumer again, and the two events were handed back to Wolverine's own recovery (an inbox row set back to Incoming is re-run by the durability agent; copying a message from the RabbitMQ dead-letter queue does not work, because the durable inbox already holds that message id as Handled and drops the copy). Every closed loop now has its proposed thank-you. The operational lesson: before trusting a queue, count its consumers.

**Governance.** New tables in the messaging database: `campaigns`, `rewards`, `calls`, `chats` and `approval_codes`. Phones stay encrypted and only in messaging; chat text is encrypted with its own data-protection purpose; approval codes are stored as an HMAC, never in plain text; queue messages and logs carry patient references and ids only. No model call was added. Airtime and data are money, so each send needs a person, a code and a provider idempotency key, and the daily cap holds even if the approver's phone is compromised.

Lesson: a test that calls a message handler directly proves the handler's logic, but not that the framework can build it. Sending the message through the bus costs the same and proves both.

Still to do: the USSD "next visit" answer prints "Miadi yako ijayo: -." when no visit is booked (visible high in Akinyi's inbox); it should say that no visit is booked and offer choice 2.

</details>


## Future work

CareLoop Africa closed its first day on 16 December 2026 with these items designed but not built, or built but not yet proven on the running stack:

- **The seeded OpenMRS journey.** The stack now runs end to end on the laptop with demo data posted through the services (step 15). `make seed` against a live OpenMRS, which creates the personas in the chart and lets `openmrs-integration` open the viral load, glucose and missed-visit loops by polling, still waits on OpenMRS finishing its first-run setup on this disk; `scripts/e2e.sh` runs after it.
- **The clickable design prototype and the 200% text check** on a 360 by 640 device, and Maestro journeys for the app.
- **Facility authentication** (`Gateway:Auth` with Entra ID or Keycloak and the care-team policy), provider signatures on the webhooks, TLS, a dedicated OpenMRS user: the eight items in [SECURITY.md](SECURITY.md).
- **k6 load tests, Toxiproxy chaos tests, Pact contracts**, and the kind cluster with Tilt.
- **A real CHT instance, a real SMS and USSD gateway sandbox, and a cloud demo** in Azure South Africa North: each is a new vendor or region and needs a yes first.
- **Speaker review of every drafted string** in isiZulu, isiXhosa, Afrikaans, Sesotho, Hausa, Yoruba, Nigerian Pidgin and Igbo, and per-language forbidden stems for the patient helper's guard; until then the packs say `templatesReviewedBySpeaker: false` and nothing is sent for real.
- **Confirming the open research items** against primary sources: residency under Kenya's Digital Health Act regulations, POPIA and the NDPA; the exact CHT referral fields; the Kenyan missed-visit definition; emergency numbers from each government's own page; the Nigeria and South Africa language choices.

## Branches and releases

Work lands on `main` in small commits, each one a pushed step with CI on it. Each phase ends with a `demo-YYYY-MM-DD` release carrying the demo video. No commit carries AI attribution; the repository's commit policy refuses it.

### Demo video: CareLoop Africa (16 December 2026)

[![Two-and-a-half-minute CareLoop Africa demo: a community referral becoming a loop with an owner and a deadline, a discreet Kiswahili SMS, the USSD reschedule, the guarded AI handover note, the three country packs, the Compose stack and the tests](.github/readme/14-three-country-demo/frame-003.jpg)](https://github.com/FionaMich/careloop-africa/releases/download/demo-2026-12-16/careloop-africa-demo-2026-12-16.mp4)

Release [`demo-2026-12-16`](https://github.com/FionaMich/careloop-africa/releases/tag/demo-2026-12-16). Ten scenes, 1920 by 1080, narrated. Synthetic data only, no keys, no real names. The test, pack and guard scenes are the real output of 16 December; the worklist, USSD and Compose scenes are expected output written from the code, as step 14 says, until the end-to-end run replaces them.

Two stills from it. The first is the stack the video ran on, every service healthy. The second is the referral becoming a loop: the CHT report for Wanjiku is accepted, and the worklist gives each open loop its rule, its owner and its clock, with the canary persona flagged as a canary.

![Demo still: docker compose ps with the gateway, five services, Postgres, RabbitMQ and the OpenMRS backend all healthy](.github/readme/14-three-country-demo/frame-112.jpg)

![Demo still: a CHT referral for Wanjiku posted to community, then the loops worklist with RedFlagBp 182/112 owned by the nurse with first contact by 17 December, HighViralLoad, MissedVisit owned by the community, AbnormalGlucose and the canary](.github/readme/14-three-country-demo/frame-040.jpg)

## Licence

MIT. See [LICENSE](LICENSE). Brand logos in the architecture diagram remain the trademarks of their owners. OpenMRS is a registered trademark of OpenMRS Inc.
