# Graph Report - MotorGuard  (2026-12-19)

## Corpus Check
- Corpus is ~35,172 words - fits in a single context window. You may not need a graph.

## Summary
- 736 nodes · 1952 edges · 30 communities (20 shown, 10 thin omitted)
- Extraction: 84% EXTRACTED · 16% INFERRED · 0% AMBIGUOUS · INFERRED: 311 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- Config and Number Text
- GDI Paints and Rendering
- Plugin Lifecycle and Menu
- Assembly and Test Plumbing
- Window Mouse and Paint
- Config Parsing and Geometry
- E2E Host and Stubs
- Compiled Getters
- MP CurrentState Fields
- Palette Tokens
- Project Files A
- Theme Classes
- Plugin Entry Points
- README Overview
- Owner Decisions and Themes
- Audit Tool
- Offline Build Script
- Rendering Architecture
- Windows and Key Colour
- Core Engine and Lessons
- Palettes List
- E2E Project Files
- Audit Project
- Night Ops Theme
- Ocean Theme
- Warm Sand Theme
- StubDev Project
- TestRunner Project

## God Nodes (most connected - your core abstractions)
1. `MotorWindow` - 70 edges
2. `Config` - 58 edges
3. `Palette` - 47 edges
4. `MotorEngine` - 40 edges
5. `Renderer` - 38 edges
6. `MotorGuardPlugin` - 28 edges
7. `FaultGuard` - 26 edges
8. `MotorGuard.Plugin` - 22 edges
9. `ViewState` - 20 edges
10. `Program` - 20 edges

## Surprising Connections (you probably didn't know these)
- `MotorGuard plugin README (source copy)` --semantically_similar_to--> `MotorGuard Mission Planner plugin`  [INFERRED] [semantically similar]
  source/README.md → README.md
- `Owner decisions (no debounce, Russian alarms only, open from map menu)` --conceptually_related_to--> `Red notifications (Потеря тяги, Перегрев, Перегрузка)`  [INFERRED]
  source/CLAUDE.md → README.md
- `approved-strings.txt (audit allowlist of string literals)` --shares_data_with--> `settings.ini settings file`  [INFERRED]
  source/tools/Audit/approved-strings.txt → README.md
- `Gate 3: Read-only metadata audit (tools/Audit)` --conceptually_related_to--> `Read-only guarantee (no writes, no hooks, no P/Invoke)`  [INFERRED]
  source/TESTING.md → README.md
- `Colour themes (Classic default, Improved, Graphite, Night ops, High contrast, Ocean, Warm sand)` --conceptually_related_to--> `Theme tokens table`  [INFERRED]
  README.md → source/DESIGN.md

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **MotorGuard release verification gates** — source_testing_core_tests, source_testing_ui_tests, source_testing_audit, source_testing_e2e, source_testing_soak, source_testing_performance [EXTRACTED 1.00]
- **Renderer, Paints and design painters** — source_claude_renderer, source_claude_paints, source_claude_ringspainter, source_claude_tapespainter [EXTRACTED 1.00]
- **Theme system (Palette, Palettes.All, Theme facade, ThemeTests)** — source_design_palette_class, source_design_palettes_list, source_design_theme_facade, source_design_theme_tests [EXTRACTED 1.00]

## Communities (30 total, 10 thin omitted)

### Community 0 - "Config and Number Text"
Cohesion: 0.08
Nodes (13): NumberText, MotorEngine, AlarmMask, Link, Message, Settings, EngineTests, PacketAgeTests (+5 more)

### Community 1 - "GDI Paints and Rendering"
Cohesion: 0.06
Nodes (26): DesignKind, Rings, Tapes, Paints, IsDisposed, Tone, Amber, AmberOnRed (+18 more)

### Community 2 - "Plugin Lifecycle and Menu"
Cohesion: 0.06
Nodes (32): PluginHost, FDMenuMap, FaultGuard, Total, FileLog, Path, ILogSink, SettingsStore (+24 more)

### Community 3 - "Assembly and Test Plumbing"
Cohesion: 0.05
Nodes (28): MotorGuard.Plugin, MotorGuard.Tests, MotorGuard.Plugin.Tests, MissionPlanner.TestSupport, MissionPlanner.Plugin, MissionPlanner, MotorGuard.Core, NUnit.Framework (+20 more)

### Community 4 - "Window Mouse and Paint"
Cohesion: 0.06
Nodes (10): Backdrop, MotorWindow, BackdropForTest, CurrentScale, HoverForTest, IsShown, WindowMenu, NoActivateWindow (+2 more)

### Community 5 - "Config Parsing and Geometry"
Cohesion: 0.09
Nodes (13): Config, SeeThrough, MessageKind, NoEscData, NoLink, None, Overheat, Overload (+5 more)

### Community 6 - "E2E Host and Stubs"
Cohesion: 0.09
Nodes (15): Program, Plugin, Author, Host, loopratehz, Name, NextRun, Version (+7 more)

### Community 7 - "Compiled Getters"
Cohesion: 0.14
Nodes (8): Getters, MpNames, CsFields, CsProps, armed, esc1_curr, esc1_temp, Mav

### Community 8 - "MP CurrentState Fields"
Cohesion: 0.11
Nodes (27): CurrentState, alt, armed, esc1_curr, esc1_rpm, esc1_temp, esc1_volt, esc2_curr (+19 more)

### Community 9 - "Palette Tokens"
Cohesion: 0.07
Nodes (27): Palette, AlarmGlowBottom, AlarmGlowTapeBottom, AlarmGlowTop, AlarmLabel, AlarmRim, AlarmText, AmberOnRed (+19 more)

### Community 10 - "Project Files A"
Cohesion: 0.11
Nodes (14): net472, Microsoft.NET.Sdk, net472, Microsoft.NET.Sdk, net472, Microsoft.NET.Sdk, net472, NUnit (3.14.0) (+6 more)

### Community 11 - "Theme Classes"
Cohesion: 0.18
Nodes (4): Classic, Graphite, HighContrast, Improved

### Community 12 - "Plugin Entry Points"
Cohesion: 0.15
Nodes (7): Plugin, Author, Host, loopratehz, Name, NextRun, Version

### Community 13 - "README Overview"
Cohesion: 0.21
Nodes (11): MotorGuard Mission Planner plugin, Rings and Tapes designs, Two-window background fade / transparent design, settings.ini settings file, MotorGuard plugin README (source copy), Gate 3: Read-only metadata audit (tools/Audit), Gate 1: Core tests, Testing MotorGuard (TESTING.md) (+3 more)

### Community 14 - "Owner Decisions and Themes"
Cohesion: 0.22
Nodes (9): Red notifications (Потеря тяги, Перегрев, Перегрузка), Colour themes (Classic default, Improved, Graphite, Night ops, High contrast, Ocean, Warm sand), MotorGuard knowledge file (CLAUDE.md), Theme token mapping (DESIGN.md names to MotorGuard use), New plugin window / new theme checklists, Layout and type (WindowLayout, Segoe UI), Design rules for Mission Planner plugin windows (DESIGN.md), QuickData reference plugin (+1 more)

### Community 16 - "Offline Build Script"
Cohesion: 0.22
Nodes (8): DISPLAY, DOTNET_CLI_TELEMETRY_OPTOUT, DOTNET_NOLOGO, DOTNET_SKIP_FIRST_TIME_EXPERIENCE, build-offline.sh script, step(), TZ, Release checklist

### Community 17 - "Rendering Architecture"
Cohesion: 0.22
Nodes (9): Paints (pens, brushes, fonts built from theme), Palette base class, Themes/, Palettes.All, Renderer, RingsPainter, TapesPainter, Palette base class with Seal(), Palettes.All list and Find, Theme facade (Theme.Current, Blend) (+1 more)

### Community 18 - "Windows and Key Colour"
Cohesion: 0.40
Nodes (6): Backdrop window, Renderer.Key transparency key colour #0B0C0E, MotorWindow, NoActivateWindow, Key-colour proof test, Gate 2: UI tests (Xvfb)

### Community 19 - "Core Engine and Lessons"
Cohesion: 0.33
Nodes (4): MotorGuard.Core engine, MotorGuardPlugin (lifecycle), MpReader (MpNames allowlist, compiled read-only getters), Gate 4: E2E host (tools/E2E, 3 time zones)

### Community 21 - "E2E Project Files"
Cohesion: 0.33
Nodes (4): net472, Microsoft.NET.Sdk, net472, Microsoft.NET.Sdk

## Knowledge Gaps
- **148 isolated node(s):** `DOTNET_CLI_TELEMETRY_OPTOUT`, `DOTNET_NOLOGO`, `DOTNET_SKIP_FIRST_TIME_EXPERIENCE`, `TZ`, `DISPLAY` (+143 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 196 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **10 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `MotorWindow` connect `Window Mouse and Paint` to `Config and Number Text`, `GDI Paints and Rendering`, `Plugin Lifecycle and Menu`, `Assembly and Test Plumbing`, `Config Parsing and Geometry`?**
  _High betweenness centrality (0.159) - this node is a cross-community bridge._
- **Are the 8 inferred relationships involving `MotorWindow` (e.g. with `MotorGuardPlugin.OpenWindow()` and `ThemeTests.Menu_RoundedCorners_TogglesRegionOnBothWindows_AndPersists()`) actually correct?**
  _`MotorWindow` has 8 INFERRED edges - model-reasoned connections that need verification._
- **What connects `DOTNET_CLI_TELEMETRY_OPTOUT`, `DOTNET_NOLOGO`, `DOTNET_SKIP_FIRST_TIME_EXPERIENCE` to the rest of the system?**
  _148 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Config and Number Text` be split into smaller, more focused modules?**
  _Cohesion score 0.08176593521421108 - nodes in this community are weakly interconnected._
- **Why does `Renderer` connect `GDI Paints and Rendering` to `Config and Number Text`, `Plugin Lifecycle and Menu`, `Assembly and Test Plumbing`, `Window Mouse and Paint`, `Config Parsing and Geometry`, `Palette Tokens`?**
  _High betweenness centrality (0.099) - this node is a cross-community bridge._
- **Are the 36 inferred relationships involving `Config` (e.g. with `MotorEngine.SetConfig()` and `ThemeTests.Frame()`) actually correct?**
  _`Config` has 36 INFERRED edges - model-reasoned connections that need verification._
- **Should `GDI Paints and Rendering` be split into smaller, more focused modules?**
  _Cohesion score 0.05524537173082574 - nodes in this community are weakly interconnected._