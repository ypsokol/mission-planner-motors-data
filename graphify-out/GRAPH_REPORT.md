# Graph Report - MotorGuard  (2026-12-19)

## Corpus Check
- Corpus is ~31,557 words - fits in a single context window. You may not need a graph.

## Summary
- 699 nodes · 1792 edges · 28 communities (21 shown, 7 thin omitted)
- Extraction: 84% EXTRACTED · 16% INFERRED · 0% AMBIGUOUS · INFERRED: 282 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- Renderer, Palette & Painters
- Config & Settings
- Window Chrome & Mouse
- Logging & Mission Planner Reader
- Number Text & Formatting
- E2E Host & Stubs
- MotorGuard Docs & Owner Decisions
- QuickData Theme Design Doc
- Mission Planner Telemetry Members
- Alarm & Message Kinds
- Project Files (csproj)
- Plugin Module Structure
- Plugin Lifecycle API
- MP Stubs & Test Support
- Audit Tool Internals
- Motor Engine & Link State
- Test Projects
- NUnit Shim
- Quality Gates & Plugin Tests
- E2E Project Files
- Backdrop & See-through Look
- Clock
- Audit Project
- Dim State
- StubDev Project
- TestRunner Project

## God Nodes (most connected - your core abstractions)
1. `MotorWindow` - 63 edges
2. `Config` - 51 edges
3. `MotorEngine` - 40 edges
4. `MotorGuardPlugin` - 28 edges
5. `Renderer` - 27 edges
6. `FaultGuard` - 24 edges
7. `Program` - 20 edges
8. `MpReader` - 19 edges
9. `ViewState` - 18 edges
10. `EngineTests` - 18 edges

## Surprising Connections (you probably didn't know these)
- `MotorGuard 1.4.0 (release README)` --semantically_similar_to--> `MotorGuard 1.4.0 (source README)`  [INFERRED] [semantically similar]
  README.md → source/README.md
- `Bugs found 1.1.0 → 1.2.0` --semantically_similar_to--> `1.2.0 fix: UTC packet stamp / 24.9-day counter / fault stop`  [INFERRED] [semantically similar]
  source/TESTING.md → README.md
- `Settings keys (visible, bg_opacity, overload_a ...)` --shares_data_with--> `settings.ini`  [INFERRED]
  source/tools/Audit/approved-strings.txt → README.md
- `Mission Planner member names (read-only allowlist)` --implements--> `Read-only contract (what the plugin does and does not touch)`  [INFERRED]
  source/tools/Audit/approved-strings.txt → README.md
- `MotorGuard 1.4.0 (release README)` --references--> `Testing MotorGuard`  [EXTRACTED]
  README.md → source/TESTING.md

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Theme pattern: Palette classes + Palettes list + Theme facade** — source_design_palette, source_design_palette_seal, source_design_palettes, source_design_theme_facade, source_design_improved_theme [EXTRACTED 1.00]
- **Runtime theme switch flow** — source_design_preparethemes, source_design_choosetheme, source_design_theme_setting, source_design_renderer_themechanged, source_design_statickey [EXTRACTED 1.00]
- **Per-theme validation: completeness, contrast, mode-colour distance** — source_design_themetests, source_design_contrast_rule, source_design_mode_colour_distance_rule, source_design_colour_rules [EXTRACTED 1.00]
- **build-offline.sh release gate pipeline** — source_build_offline, source_testing_core_tests, source_testing_ui_tests, source_testing_read_only_audit, source_testing_e2e, source_testing_chaos_soak, source_testing_performance [EXTRACTED 1.00]
- **Two-window see-through look (Backdrop + MotorWindow + key colour)** — source_claude_backdrop, source_src_motorguard_plugin_motorwindow, source_src_motorguard_plugin_renderer, source_claude_config_seethrough, source_claude_key_colour_proof_test [EXTRACTED 1.00]
- **Read-only enforcement of Mission Planner access** — readme_read_only_contract, source_claude_mpreader, source_testing_read_only_audit, source_tools_audit_approved_strings_mp_member_names [INFERRED 0.85]

## Communities (28 total, 7 thin omitted)

### Community 0 - "Renderer, Palette & Painters"
Cohesion: 0.06
Nodes (17): DesignKind, Rings, Tapes, Palette, Tone, Amber, AmberOnRed, Grey (+9 more)

### Community 1 - "Config & Settings"
Cohesion: 0.08
Nodes (14): Config, SeeThrough, FaultGuard, Total, ILogSink, SettingsStore, InteractionTests, MemLog (+6 more)

### Community 2 - "Window Chrome & Mouse"
Cohesion: 0.06
Nodes (15): Backdrop, MotorWindow, BackdropForTest, CurrentScale, HoverForTest, IsShown, WindowMenu, NoActivateWindow (+7 more)

### Community 3 - "Logging & Mission Planner Reader"
Cohesion: 0.06
Nodes (30): FileLog, Path, MotorGuardPlugin, Author, Engine, MenuItem, Name, SettingsPath (+22 more)

### Community 4 - "Number Text & Formatting"
Cohesion: 0.12
Nodes (10): NumberText, MotorEngine, AlarmMask, Link, Message, Settings, EngineTests, PacketAgeTests (+2 more)

### Community 5 - "E2E Host & Stubs"
Cohesion: 0.09
Nodes (15): Program, Plugin, Author, Host, loopratehz, Name, NextRun, Version (+7 more)

### Community 6 - "MotorGuard Docs & Owner Decisions"
Cohesion: 0.05
Nodes (41): Background opacity / Transparent design, ESC telemetry (esc1..4_curr/_temp/_volt), Mission Planner, MotorGuard 1.4.0 (release README), No link / No ESC data status, Red notifications (Потеря тяги / Перегрев / Перегрузка), ArduPilot Quad X motor numbering, Rings design (+33 more)

### Community 7 - "QuickData Theme Design Doc"
Cohesion: 0.06
Nodes (35): Card roles (main/accent, power, bar, status strip), ChooseTheme (menu handler), Window components (top bar, value row, bar card, mode card, status strip, footer), Derived tokens (Teal, TealLabel, ModeRtl, ...), Design rules for Mission Planner plugin windows, GDI vector icons (16-unit grid, battery/thermometer/snowflake), Graphite theme, High contrast theme (+27 more)

### Community 8 - "Mission Planner Telemetry Members"
Cohesion: 0.11
Nodes (27): CurrentState, alt, armed, esc1_curr, esc1_rpm, esc1_temp, esc1_volt, esc2_curr (+19 more)

### Community 9 - "Alarm & Message Kinds"
Cohesion: 0.18
Nodes (9): MessageKind, NoEscData, NoLink, None, Overheat, Overload, ThrustLoss, RenderTests (+1 more)

### Community 10 - "Project Files (csproj)"
Cohesion: 0.11
Nodes (14): net472, Microsoft.NET.Sdk, net472, Microsoft.NET.Sdk, net472, Microsoft.NET.Sdk, net472, NUnit (3.14.0) (+6 more)

### Community 11 - "Plugin Module Structure"
Cohesion: 0.25
Nodes (4): MotorGuard.Plugin, MotorGuard.Core, Edition, Sites

### Community 12 - "Plugin Lifecycle API"
Cohesion: 0.13
Nodes (9): Plugin, Author, Host, loopratehz, Name, NextRun, Version, PluginHost (+1 more)

### Community 13 - "MP Stubs & Test Support"
Cohesion: 0.22
Nodes (4): MissionPlanner.TestSupport, MissionPlanner.Plugin, MissionPlanner, Program

### Community 16 - "Motor Engine & Link State"
Cohesion: 0.22
Nodes (8): AlarmKind, Overheat, Overload, ThrustLoss, LinkState, Live, Lost, NoLink

### Community 17 - "Test Projects"
Cohesion: 0.32
Nodes (3): MotorGuard.Tests, MotorGuard.Plugin.Tests, NUnit.Framework

### Community 18 - "NUnit Shim"
Cohesion: 0.38
Nodes (4): CategoryAttribute, Name, TestAttribute, TestFixtureAttribute

### Community 19 - "Quality Gates & Plugin Tests"
Cohesion: 0.33
Nodes (5): Key-colour proof test, MotorGuard.Plugin, MpReader.cs (MpNames allowlist), Key-colour proof (54 frames), Gate 2: UI tests (MotorGuard.Plugin.Tests, Xvfb)

### Community 20 - "E2E Project Files"
Cohesion: 0.33
Nodes (4): net472, Microsoft.NET.Sdk, net472, Microsoft.NET.Sdk

### Community 21 - "Backdrop & See-through Look"
Cohesion: 0.40
Nodes (4): Backdrop window, Config.SeeThrough, MissionMap 1.2.0, Open state remembered (visible in settings.ini)

### Community 24 - "Dim State"
Cohesion: 0.67
Nodes (3): Dim, Grey, Normal

## Knowledge Gaps
- **132 isolated node(s):** `DOTNET_CLI_TELEMETRY_OPTOUT`, `DOTNET_NOLOGO`, `DOTNET_SKIP_FIRST_TIME_EXPERIENCE`, `TZ`, `DISPLAY` (+127 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 186 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **7 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `MotorWindow` connect `Window Chrome & Mouse` to `Renderer, Palette & Painters`, `Config & Settings`, `Logging & Mission Planner Reader`, `Alarm & Message Kinds`, `Backdrop & See-through Look`?**
  _High betweenness centrality (0.165) - this node is a cross-community bridge._
- **Are the 6 inferred relationships involving `MotorWindow` (e.g. with `MotorGuardPlugin.OpenWindow()` and `InteractionTests.Menu_EnglishItems_SwitchDesign_PinAndSize_Persist()`) actually correct?**
  _`MotorWindow` has 6 INFERRED edges - model-reasoned connections that need verification._
- **What connects `DOTNET_CLI_TELEMETRY_OPTOUT`, `DOTNET_NOLOGO`, `DOTNET_SKIP_FIRST_TIME_EXPERIENCE` to the rest of the system?**
  _132 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Renderer, Palette & Painters` be split into smaller, more focused modules?**
  _Cohesion score 0.06 - nodes in this community are weakly interconnected._
- **Why does `MotorGuard.Plugin` connect `Quality Gates & Plugin Tests` to `MotorGuard Docs & Owner Decisions`, `Plugin Module Structure`, `Backdrop & See-through Look`?**
  _High betweenness centrality (0.099) - this node is a cross-community bridge._
- **Are the 30 inferred relationships involving `Config` (e.g. with `MotorEngine.SetConfig()` and `InteractionTests.CreateDispose()`) actually correct?**
  _`Config` has 30 INFERRED edges - model-reasoned connections that need verification._
- **Should `Config & Settings` be split into smaller, more focused modules?**
  _Cohesion score 0.07589781562384303 - nodes in this community are weakly interconnected._