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
	IMAGE="$(IMAGE)" bash scripts/dev/build-local-image.sh
