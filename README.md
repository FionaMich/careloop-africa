# CareLoop Africa

Closing the loop between the clinic, the community health worker and the patient, on any phone, in Kenya, South Africa and Nigeria. Built on OpenMRS 3. All data is synthetic.

Status: phase 1 and phase 2 core built on 16 December 2026 in one session; the patient app and the OpenMRS 3 panel module are the next tickets. See [What is built and what is not](#what-is-built-and-what-is-not).

## At a glance

A high blood pressure reading, a high viral load or a community referral is recorded, and then nobody acts on it. CareLoop Africa turns each one into a loop with an owner and a deadline, reminds the right person, and closes it with evidence.

- Clinicians see open loops inside OpenMRS 3 and on a facility worklist sorted by urgency.
- Community health workers get follow-up tasks in the shape their own app (the Community Health Toolkit) already uses, and their referrals arrive at the facility.
- Patients get a discreet message by SMS, a USSD menu in their own language, or the Android app. A message never names a condition, a medicine, a clinic type or a result; a test fails the build if it does.
- One codebase, three country packs: `MARKET=ke`, `za` or `ng` changes languages, consent wording, emergency numbers, phone and id formats, timers and thresholds, and nothing in the core.

## Architecture

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/architecture/architecture-dark.png">
  <img alt="CareLoop Africa architecture: clinician, community worker and patients around five .NET services, OpenMRS 3, RabbitMQ, PostgreSQL and one guarded Claude call" src=".github/readme/architecture/architecture-light.png">
</picture>

| Part | What it does | Where |
| --- | --- | --- |
| `openmrs-integration` | Polls OpenMRS 3 over FHIR R4, publishes small events (ids, codes, values, dates), serves a read-only MCP server | `services/openmrs-integration` |
| `loops` | The loop state machine, clinician rules, timers and escalation, the worklist, the guarded AI summary | `services/loops` |
| `community` | The fake Community Health Toolkit: referrals in, follow-up tasks out, a daily cap per worker | `services/community` |
| `messaging` | SMS and USSD from approved templates, consent and opt-out, the web phone simulator | `services/messaging` |
| `patient-api` | Device sign-in by SMS code, sync up and down, content-free push, revoke and wipe | `services/patient-api` |
| `gateway` | YARP: one front door, rate limit, size cap, security headers | `gateway` |
| `markets/` | The three country packs and the contract tests every pack must pass | `markets` |
| `openmrs/seed.py` | Deterministic synthetic personas and the canary record into OpenMRS | `openmrs` |

How it runs: [docs/deploy/docker.md](docs/deploy/docker.md) (Compose, the chiselled images, health probes) and [docs/deploy/kubernetes.md](docs/deploy/kubernetes.md) (the Helm charts and how they would run on kind or AKS).

## Run it

```bash
cp .env.example .env            # add ANTHROPIC_API_KEY only if you want the live summary; everything else works without it
make up                         # OpenMRS 3, five services, gateway, RabbitMQ, Postgres (first start pulls about 3 GB)
make seed                       # Wanjiku, Otieno, Baraka, Thandiwe, Funmilayo and the canary, plus consents and a CHP referral
open http://localhost:8080/worklist     # the clinician's worklist
open http://localhost:8080/simulator    # the fake phone: SMS and USSD
open http://localhost:8090/openmrs/spa  # OpenMRS 3 (demo login admin / Admin123)
```

Switch country: `make up MARKET=za` or `MARKET=ng`.

## Testing

| Command | What it runs |
| --- | --- |
| `make test` | Unit and integration tests (Testcontainers starts real Postgres and RabbitMQ) |
| `make test-edge` | Only the edge-case tests, printed as a table of ids from [docs/edge-cases.md](docs/edge-cases.md) |
| `make test MARKET=za` | The same core tests against another country pack |
| `make test-mcp` | Contract tests for the OpenMRS MCP server: schemas, scopes, refusals, no personal data |
| `make eval` | The summary guard over the golden set: every advising or ungrounded line dropped |
| `make test-mobile` | The patient app's Jest tests: red-flag bands, offline outbox, PIN lock and wipe, discreet strings (see [section 09](docs/sections/09-mobile-app.md)) |
| `make test-all` | Everything, as CI runs it |

Every edge case has an id (`EC-MSG-01`, `EC-LOOP-05`, …), the test is named with it, and the report shows it green or red. The canary patient `Zzyzx-Test` proves no patient value reaches a log, event, trace or URL.

## Why each technology was chosen

| Choice | Why |
| --- | --- |
| OpenMRS 3 | The open-source medical record behind KenyaEMR and Nigeria's NMRS; read over its FHIR R4 API, its database never touched ([ADR 0001](docs/adr/0001-openmrs-not-openemr.md), [ADR 0005](docs/adr/0005-openmrs-sign-in.md)) |
| .NET 10 microservices, EF Core, Wolverine, RabbitMQ | One database per service, the outbox so a save and its event cannot disagree, idempotent consumers so a duplicate changes nothing |
| YARP | One gateway, rate limit and headers in one place |
| Country packs as JSON | Adding a country is a file, not a branch ([ADR 0004](docs/adr/0004-three-country-packs.md)) |
| Claude through Anthropic's API | One summarising call, masked inputs, clinician approval, US-only processing on synthetic data ([ADR 0003](docs/adr/0003-model-provider.md)) |
| React Native with Expo | One Android app for low-end phones, offline-first, encrypted store, PIN lock |
| SMS and USSD | Reach patients without smartphones or data |

## Governance

Where each piece of data lives: [data map](docs/governance/data-map.md), [residency register](docs/governance/residency-register.md), [vendor register](docs/governance/vendor-register.md), [retention schedule](docs/compliance/retention-schedule.md). The one model call has a [call card](docs/ai-governance/model-calls/loop-summary.md). Each country's law is in [ADR 0002](docs/adr/0002-residency-and-hosting.md) and `markets/<code>/pack.json`.

## How this was built

One working day, 16 December 2026, with Claude Code, following [AGENTS.md](AGENTS.md). Each step has a section document and a learning note.

| Step | Section | Learn |
| --- | --- | --- |
| 00 | [Accounts and research](docs/sections/00-accounts-and-research.md) | |
| 01 | [Repository, CI and harness](docs/sections/01-repo-ci-and-harness.md) | [note](docs/learn/01-repo-ci-and-harness.md) |
| 02 | [OpenMRS 3 locally](docs/sections/02-openmrs-local.md) | |
| 03 | [openmrs-integration](docs/sections/03-openmrs-integration.md) | [note](docs/learn/03-openmrs-integration.md) |
| 04 | [Loops engine](docs/sections/04-loops-engine.md) | [note](docs/learn/04-loops-engine.md) |
| 05 | [Community referrals](docs/sections/05-community-referrals.md) | |
| 06 | [Messaging, SMS and USSD](docs/sections/06-messaging-sms-ussd.md) | [note](docs/learn/06-messaging-sms-ussd.md) |
| 07 | [Open loops panel](docs/sections/07-o3-open-loops-panel.md) | |
| 08 | [Mobile design prototype](docs/sections/08-mobile-design-prototype.md) | |
| 09 | [patient-api and the app](docs/sections/09-mobile-app.md) | |
| 10 | [AI loop summary](docs/sections/10-ai-loop-summary.md) | [note](docs/learn/10-ai-loop-summary.md) |
| 11 | [Market pack framework](docs/sections/11-market-pack-framework.md) | [note](docs/learn/11-market-pack-framework.md) |
| 12 | [South Africa pack](docs/sections/12-south-africa-pack.md) | |
| 13 | [Nigeria pack](docs/sections/13-nigeria-pack.md) | |
| 14 | [Three-country demo](docs/sections/14-three-country-demo.md) | |

Screenshots of the running stack are added under `.github/readme/<section>/` as each demo step is recorded; the daily summary is in [docs/daily/2026-12-16.md](docs/daily/2026-12-16.md).

## What is built and what is not

Built and tested: the five services with migrations, the Expo patient app with its Jest tests, the gateway, the three country packs with 40 contract tests each, the loop rules and summary guard with their tests, the Docker Compose stack with OpenMRS 3, the seed script, the Helm charts, CI.

Not built yet: the OpenMRS 3 frontend module (`apps/o3-open-loops`), the clickable design prototype, Maestro journeys, the k6 load script, the recorded demo video. Each is listed in its section document with what it needs.

## Licence

MIT. Brand logos in the architecture diagram remain the trademarks of their owners. OpenMRS is a registered trademark of OpenMRS Inc.
