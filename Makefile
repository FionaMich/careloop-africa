SHELL := /bin/bash
.SHELLFLAGS := -eo pipefail -c
.DEFAULT_GOAL := help
DOTNET ?= $(shell command -v dotnet 2>/dev/null || echo $(HOME)/.dotnet/dotnet)
COMPOSE := docker compose
MARKET ?= ke
SLN := CareLoopAfrica.slnx

.PHONY: help up up-from-registry down build new-service seed test test-edge test-e2e test-web test-regression seed-synthea test-contract test-mcp eval chaos load interview cluster-up screenshots chain chain-bench deploy destroy test-all mobile test-mobile test-o3 video eval-live eval-discretion ai-usage docs-pdf

help: ## List commands
	@grep -E '^[a-z-]+:.*## ' $(MAKEFILE_LIST) | awk -F ':.*## ' '{printf "  %-14s %s\n", $$1, $$2}'

up: ## Whole stack in Docker Compose: OpenMRS 3, five services, gateway, fake SMS gateway and fake CHT. MARKET=ke|za|ng
	MARKET=$(MARKET) $(COMPOSE) up --build -d
	@echo "gateway http://localhost:8080  worklist http://localhost:8080/worklist  phone simulator http://localhost:8080/simulator  OpenMRS http://localhost:8090/openmrs/spa (admin / Admin123, demo login)  rabbitmq http://localhost:15672"

REGISTRY ?= ghcr.io/fionamich/careloop-africa
up-from-registry: ## Pull the images CI built and scanned from main, tag them local, start the stack without building. MARKET=ke|za|ng
	for s in gateway openmrs-integration loops community messaging patient-api; do docker pull -q $(REGISTRY)/$$s:main && docker tag $(REGISTRY)/$$s:main careloop-africa/$$s:local; done
	MARKET=$(MARKET) $(COMPOSE) up -d --no-build
	@echo "gateway http://localhost:8080  worklist http://localhost:8080/worklist  phone simulator http://localhost:8080/simulator  OpenMRS http://localhost:8090/openmrs/spa (admin / Admin123, demo login)"

down: ## Stop the stack and drop its volumes
	$(COMPOSE) down -v

build: ## Build every .NET project
	$(DOTNET) build $(SLN) -c Release --nologo

new-service: ## Generate a service from the template: make new-service NAME=kebab-name
	@test -n "$(NAME)" || { echo "usage: make new-service NAME=kebab-name"; exit 1; }
	./scripts/new-service.sh $(NAME)

seed: ## Deterministic synthetic personas and canary records into OpenMRS, consents and a community worker (stack must be up)
	MARKET=$(MARKET) $(COMPOSE) run --rm seed

SYNTHEA_JAR ?= $(HOME)/.cache/synthea/synthea-with-dependencies.jar
POPULATION ?= 10000
seed-synthea: ## Synthea people with high blood pressure or type 2 diabetes (POPULATION=10000), local names, loaded into OpenMRS; niced so the laptop stays usable. Stack must be up
	@test -f $(SYNTHEA_JAR) || { echo "download https://github.com/synthetichealth/synthea/releases/download/master-branch-latest/synthea-with-dependencies.jar to $(SYNTHEA_JAR)"; exit 1; }
	SYNTHEA_JAR=$(SYNTHEA_JAR) ./scripts/synthea-population.sh $(MARKET) $(POPULATION)
	cd openmrs && SYNTHEA_DIR=synthea/$(MARKET)/csv MARKET=$(MARKET) WORKERS=2 nice -n 10 python3 synthea_load.py

test: ## Unit and integration tests for the current MARKET (Testcontainers starts real Postgres and RabbitMQ)
	MARKET=$(MARKET) $(DOTNET) test --solution $(SLN) --report-xunit-trx --results-directory artifacts/tests

test-edge: ## Only the edge-case tests, printed as a table of IDs
	@mkdir -p artifacts
	MARKET=$(MARKET) $(DOTNET) test --solution $(SLN) --filter-trait "Category=EdgeCase" --output Detailed --ignore-exit-code 8 | tee artifacts/edge-cases.log
	@./scripts/edge-case-report.sh artifacts/edge-cases.log

test-e2e: ## End-to-end journey against the running stack (make up && make seed first); the Maestro app journeys when maestro and an Android device are present
	./scripts/e2e.sh
	@if command -v maestro >/dev/null 2>&1; then maestro test apps/mobile/.maestro; else echo "maestro not installed: app journeys in apps/mobile/.maestro skipped"; fi
	$(MAKE) test-web

test-web: ## Browser QA against the running stack (make up && make seed first): Playwright, then Selenium on the same Chromium
	cd tests/web && npm ci --no-audit --no-fund && npx playwright install chromium && npx playwright test
	cd tests/selenium && uv venv -q --allow-existing .venv && uv pip install -q --python .venv/bin/python -r pyproject.toml && CHROME="$$(ls $$HOME/.cache/ms-playwright/chromium-*/chrome-linux64/chrome | tail -1)" .venv/bin/pytest

test-regression: ## Every test that guards a bug already found and fixed: .NET (trait Regression), then Playwright (@regression) and Selenium (-m regression) when the stack is up
	MARKET=$(MARKET) $(DOTNET) test --solution $(SLN) --filter-trait "Category=Regression" --output Detailed
	@if curl -sf localhost:8080/health/live >/dev/null; then cd tests/web && npx playwright test --grep @regression && cd ../selenium && CHROME="$$(ls $$HOME/.cache/ms-playwright/chromium-*/chrome-linux64/chrome | tail -1)" .venv/bin/pytest -m regression; else echo "stack not running: browser regression tests skipped (make up && make seed)"; fi

test-contract: ## Pact contract tests between products
	@echo "no Pact contracts: no other product calls CareLoop Africa"; exit 0

test-mcp: ## Contract tests for the read-only OpenMRS MCP server: schemas, scopes, refusals, no personal data
	$(DOTNET) test services/openmrs-integration/tests/CareLoop.OpenmrsIntegration.Tests/CareLoop.OpenmrsIntegration.Tests.csproj --filter-trait "Category=Mcp" --output Detailed

eval: ## Loop summary guard against evals/loop-summary/golden.jsonl, offline with a scripted model
	$(DOTNET) test services/loops/tests/CareLoop.Loops.Tests/CareLoop.Loops.Tests.csproj --filter-trait "Category=Eval" --output Detailed

eval-live: ## Live AI evaluation against Anthropic with real credit (ANTHROPIC_API_KEY in .env); results in evals/results/
	set -a; . ./.env; set +a; $(DOTNET) test services/loops/tests/CareLoop.Loops.Tests/CareLoop.Loops.Tests.csproj -c Release --filter-trait "Category=LiveEval" --output Detailed

eval-discretion: ## Discretion red team over every template of MARKET through the running stack: cheap reads plus one strong read
	curl -sS -X POST "http://localhost:8080/loops/v1/ai/discretion-audit?market=$(MARKET)&reads=3&strong=true" | python3 -m json.tool

ai-usage: ## Today's AI spend and calls from the running stack's ledger
	curl -sS http://localhost:8080/loops/v1/ai/usage | python3 -m json.tool

chaos: ## Fault injection: duplicate and out-of-order events, a consumer killed mid-batch (runs as tests)
	MARKET=$(MARKET) $(DOTNET) test --solution $(SLN) --filter-trait "Category=Chaos" --output Detailed

load: ## k6 on the busiest path (readings sync) against the running stack; results in artifacts/load/
	@mkdir -p artifacts/load
	k6 run --summary-export artifacts/load/sync.json load/sync.js

interview: ## Print the interview questions with the file that answers each
	@cat docs/interview.md

cluster-up: ## Local kind cluster with Tilt (phase 3, not built)
	@echo "phase 3: needs Fiona's approval (AGENTS.md section 5)"; exit 1

screenshots: ## Capture README screenshots from the running stack into .github/readme/
	./scripts/screenshots.sh

chain chain-bench: ## No ledger in CareLoop Africa (brief: blockchain is out of scope)
	@echo "no ledger in this product"; exit 0

deploy destroy: ## Cloud demo is phase 3 and needs Fiona's approval
	@echo "phase 3: needs Fiona's approval (AGENTS.md section 5)"; exit 1

mobile: ## Start the patient app with Expo (EXPO_PUBLIC_API_URL defaults to http://localhost:8080)
	cd apps/mobile && npm install --no-audit --no-fund && npx expo start

test-mobile: ## Patient app unit tests: red-flag rules, sync queue, lock and wipe (no device needed)
	cd apps/mobile && npm install --no-audit --no-fund && npm test

test-o3: ## OpenMRS 3 module tests: worklist order, deadline words, close-with-evidence rule (Node only, no OpenMRS tooling)
	node --test apps/o3-open-loops/src/*.test.ts

video: ## Narrate and render the demo video with ElevenLabs and Remotion (ELEVENLABS_API_KEY in video/.env)
	$(MAKE) -C video

docs-pdf: ## Render docs/ Markdown drafts to A4 PDFs beside them, then move each draft to the Trash (the three files CLAUDE.md loads stay Markdown)
	node scripts/docs-pdf.mjs
	find docs -name "*.md" ! -path docs/brief.md ! -path docs/build-outline.md ! -path docs/research/sources.md -exec gio trash {} +

test-all: build test test-edge test-mcp eval chaos test-contract ## Everything above, as CI runs it
