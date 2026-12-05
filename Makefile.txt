# Build FishStock for OpenBench: make EXE=Engine-ABCDEFGH
EXE ?= FishStock
PROJECT = FishStock.Uci/FishStock.Uci.csproj
ASM = FishStock.Uci
OUT = .openbench_build

ifeq ($(OS),Windows_NT)
    SUFFIX = .exe
else
    SUFFIX =
endif

OUTFILE = $(if $(findstring .exe,$(EXE)),$(EXE),$(EXE)$(SUFFIX))

.PHONY: all
all:
	dotnet publish $(PROJECT) -c Release -o $(OUT) -p:PublishSingleFile=true --self-contained false
	cp $(OUT)/$(ASM)$(SUFFIX) $(OUTFILE)
