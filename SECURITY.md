# Security

How CareLoop Africa is defended, where its trust boundaries are, and what a real deployment must change. Written for a security engineer reading the repository cold. Everything here runs on synthetic data; no real patient has ever been in this system.

## Report a vulnerability

Open a private security advisory on this repository (Security, then Report a vulnerability). Do not open a public issue for a vulnerability. Expect an acknowledgement within three days.

## Threat model

| Asset | Threat | Control |
| --- | --- | --- |
| A patient's condition, medicine or result | Seen by whoever holds a shared phone, or by a telecom, or in a log | Messages come only from approved templates that name nothing (`EC-MSG-01`, tested in every language); the app has a neutral name and icon, a PIN lock, content-free push, and a wipe; logs, traces, events and URLs carry ids only, proven by a canary record |
| A patient's phone number | Read from a database dump, a log or a URL | Stored in two services only, encrypted with ASP.NET Data Protection, looked up through a peppered HMAC; never in an event, a log or a URL |
| A device session | Stolen token, brute-forced sign-in code | 256-bit random tokens stored as HMAC-SHA256; six-digit codes hashed, five attempts, ten minutes; `auth/start` answers 202 whether or not the number exists; a second device waits for confirmation from the first (`EC-APP-05`); a revoke returns 401 with `wipe: true` |
| The medical record (OpenMRS) | Our services write to it or read more than they should | Read-only FHIR and REST calls with a dedicated login (ADR 0005); the OpenMRS database is never a dependency; the MCP server exposes read tools only, scoped by the patient reference the gateway sets |
| The model call | Prompt injection through record text, a name or phone in the prompt, advice invented for a patient | The one call receives codes, dates and values only; retrieved text is not placed in the prompt; every output line must cite exactly one loop token or it is dropped; advice, doses and instructions are dropped; a clinician approves before anything is used; a plain list is the fallback; an `ai_events` row per call |
| A service or the broker | A compromised container pivots to another service's database or the internet | One Postgres login pair per service (migrator and app, the app login cannot change schema); chiselled, non-root, read-only-filesystem images; a default-deny NetworkPolicy per chart (ingress from the gateway only, egress to Postgres, RabbitMQ, the collector and DNS) |
| The repository | A key or a credential committed | gitleaks on every push and in pre-commit, a forbidden-files check, `.env` ignored and the example file holds empty values; the history has been scanned clean |

## Trust boundaries and the network

```
 phone / browser / CHT ──HTTP(S)──▶ gateway (YARP) ──HTTP──▶ one of five services ──SQL──▶ its own database
                                        │                          │ AMQP
                                        │                          ▼
                                        │                      RabbitMQ (outbox in, inbox out)
                                        │
                                        └──── /mcp, /worklist, /simulator are the only anonymous routes, local demo only
 openmrs-integration ──HTTP, read only──▶ OpenMRS 3 (FHIR R4 and REST); nothing writes to OpenMRS
 loops ──HTTPS──▶ api.anthropic.com (one summarising call, masked input, only when a key is present)
```

- **One front door.** The gateway is the only thing a client talks to: per-client rate limit (100 a minute), a 1 MB body cap, security headers, problem-details errors, no query strings in logs, a timeout per route, and an authorization policy per route that turns into JWT validation with `Gateway:Auth:Enabled=true`.
- **Services talk through events, not to each other.** The only service-to-service HTTP call is patient-api asking messaging to send a sign-in code. Everything else flows through RabbitMQ, written in the same transaction as the row that caused it (outbox) and applied once (inbox keyed by event id).
- **Compose ports.** Only the gateway (8080) and OpenMRS (8090) listen on every interface, so a phone on the same Wi-Fi can reach them. The five services, Postgres, RabbitMQ and its console are bound to `127.0.0.1`.
- **Kubernetes.** Each chart carries a `NetworkPolicy` (default deny both ways), a non-root security context, `readOnlyRootFilesystem`, dropped capabilities, resource limits, a pod disruption budget and a workload identity per service account. Secrets come from a secret store through the CSI driver, never from values files.
- **Containers.** Chiselled Ubuntu base with no shell or package manager; the health probe runs the application binary; Trivy fails CI on any CRITICAL or HIGH vulnerability with a fix.

## What a real deployment must change

Known, documented and not hidden. Each item is a ticket for the first production phase.

1. **Facility endpoints are unauthenticated locally.** Rules, loop closure, revocation, the CHT webhook, the consent PUT and the gateway webhooks accept any caller inside the Compose network. Turn on `Gateway:Auth` (Entra ID or Keycloak) and the `care-team` policy, and verify provider signatures on the webhooks.
2. **Default peppers and keys.** `Messaging:PhonePepper` and `PatientApi:Pepper` default to a value containing `not-for-production`; the Data Protection key ring is unencrypted at rest. Set both from a secret store and protect the ring with a certificate.
3. **OpenMRS login.** Compose uses the public demo credential for its read-only purpose. Create a dedicated OpenMRS user with FHIR read privileges only.
4. **The MCP patient header** is trusted because the gateway is meant to set it from the verified session. In a deployment the route sits behind the care-team policy and the gateway strips the header from clients.
5. **TLS** terminates at the gateway or the ingress (cert-manager in the charts); local runs are plain HTTP on localhost.
6. **Per-phone rate limit on `auth/start`** to stop SMS flooding; the gateway limit is per client only.
7. **Helper access and minors** (`EC-APP-06`) are not implemented; one identity per device.
8. **Model residency.** Anthropic's US processing is lawful here only because the data is synthetic (ADR 0003). A real deployment needs a transfer basis or an in-country model.

## Non-negotiable rules the tests enforce

- Synthetic data only, labelled synthetic on every screen and generated document.
- Patient identity always comes from the verified session, never from a request body or a model's tool arguments.
- The assistant never diagnoses, changes medicines or invents advice; red-flag readings skip the model and follow the emergency path.
- Every write to a patient (a message, a booking) needs a confirmation or a human approval.
- No patient value in a log, trace, queue message, cache key, sync log or URL. The canary record `Zzyzx-Test` exists to prove it.
