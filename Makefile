SHELL := /bin/bash
DOTNET ?= dotnet
IMAGE ?= arqop/miningcore:vardiff-fractional-local
BUILDER_IMAGE ?= arqop/miningcore:vardiff-fractional-builder

.PHONY: help build test test-focused schema image

help:
	@echo "build        Publish Miningcore and compile required native libraries"
	@echo "test         Build native libraries and run the complete test suite"
	@echo "test-focused Run the miner reconnect tracker tests"
	@echo "schema       Regenerate the committed config schema"
	@echo "image        Build the local production container image"

build:
	cd src/Miningcore && $(DOTNET) publish -c Release --framework net10.0 -o ../../build

test:
	$(DOTNET) test src/Miningcore.Tests/Miningcore.Tests.csproj -p:IsTestProject=true -v:minimal

test-focused:
	$(DOTNET) test src/Miningcore.Tests/Miningcore.Tests.csproj --filter FullyQualifiedName~WorkerActivityTrackerTests -p:MiningcoreStratumListenerSmoke=true -p:IsTestProject=true -v:minimal

schema:
	$(DOTNET) run --project src/Miningcore -- --generate-config-schema src/Miningcore/config.schema.json

image:
	@set -euo pipefail; \
	if [[ -n "$$(git status --porcelain)" ]]; then \
		echo "make image requires a clean committed checkout" >&2; exit 1; \
	fi; \
	context_dir=$$(mktemp -d); \
	trap 'rm -rf "$$context_dir"' EXIT; \
	git clone --local --no-hardlinks . "$$context_dir/source"; \
	docker build -t "$(IMAGE)" "$$context_dir/source"
