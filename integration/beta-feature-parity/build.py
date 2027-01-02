"""Build the beta candidate from captured references; never install game files.

The complete Runtime reconstruction is derived from the owner's captured 1.5.0,
not the older 1.2 fork base. Output is beta-only and separate from the stable pack.
Use Roslyn 4.12+ and a .NET 8 host. No native/third-party reference DLL is shipped.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PINS = {
    'Seapower-Scripts.dll': 'd3efd98fa563a48c669ce1d2cf83ca87998fd3721abed48df32f62bf8d25a928',
    'Noesis.NoesisGUI.dll': '9945900638b4502ea7aea3686614edfbc8d6f6b686dfa105250342522ed5527d',
    'AnchorChain.dll': '5e5724b511d747fbaaf4002de6ce2a60562d86b80ba84ce52fe469daa8ce5e31',
    'AnchorChain.Preloader.dll': '1ee1570f1e7f457ffa63c24ee4085b2cdea8069ea8cebf146de5ef027eaa3984',
    'IdentifyExpanded.dll': '215af03b37653e0b785e8fad3f977f9883646e846f2c3b6648bc831149e552f1',
    'SeaPowerPopOut.dll': '650f4c11e41282e2ce96367474bc53e59c6a2a8d481f7eb1d66dbd3effce0bcb',
    'ContactLog.dll': 'a1b8b450df0933df61984651fe2b19138acd605aa4b526bbfc23565d8295015e',
    'SeaPowerSquadPanel.dll': 'b0ccafb34e942c10617fe763ba71e2eb9f2b488f52ea234030871593af643ac4',
    'CombatCosts.dll': '8f7195ff1540d1901446b3783789c84e1f76bebe943da7606afd85f9dd3d78bc',
    '0Harmony.dll': '1a21cc03424fc82c3dd1346905d16494536b9595ae4162228d99fb7c285c1031',
    'BepInEx.dll': 'c65b42034bc8ffb9f0b336e416dc3884e3f99fc5a5a89eb1f2ff7868412322cd',
    'Mono.Cecil.dll': '7ae470288fff4a402899c254d0a76cefef55877f5c54f96e83c797cc5bb6e2f6',
    'UnityEngine.CoreModule.dll': '4a5d7300d9ffe075e0216570689a9f090e04bbf6ace60abc69ea9401c42a0c62',
    'UnityEngine.InputLegacyModule.dll': 'd4432ae56ce09d38fe07a004ee43c0a7c2b2f0676b233e54eb316fd1ab4d1808',
    'UnityEngine.IMGUIModule.dll': '7a28b268c7c561b337121675e634aaaf63af19a60ce4e9b92875cd6df8356053',
}


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--capture', type=Path, required=True)
    parser.add_argument('--dotnet', required=True)
    parser.add_argument('--compiler', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--revision', default='R16-20261125-reconciled-20261201-093-261130-d3efd98f')
    a = parser.parse_args()
    capture = a.capture.resolve()
    receipt = json.loads((capture / 'capture.json').read_text(encoding='utf-8-sig'))
    if receipt['native_sha256'] != PINS['Seapower-Scripts.dll']:
        raise SystemExit('This candidate targets Sea Power 0.9.3-261130 (d3efd98f) only.')
    for ref in receipt['references']:
        if sha(capture / ref['path']) != ref['sha256']:
            raise SystemExit('Capture integrity failure: ' + ref['path'])
    refs = capture / 'references'
    managed = refs / 'managed'
    core = refs / 'bepinex/core'
    preloader = refs / 'bepinex/plugins/AnchorChain.Preloader.dll'
    workshop = refs / 'workshop/library-1'
    author = {
        'AnchorChain.dll': workshop / '3380210757/AnchorChain.dll',
        'IdentifyExpanded.dll': workshop / '3790594162/IdentifyExpanded.dll',
        'SeaPowerPopOut.dll': workshop / '3826396311/SeaPowerPopOut.dll',
        'ContactLog.dll': workshop / '3819427362/ContactLog.dll',
        'SeaPowerSquadPanel.dll': workshop / '3818251045/SeaPowerSquadPanel.dll',
        'CombatCosts.dll': workshop / '3807187341/CombatCosts.dll',
    }
    inputs = dict(author)
    inputs.update({n: managed / n for n in ['Seapower-Scripts.dll', 'Noesis.NoesisGUI.dll',
        'UnityEngine.CoreModule.dll', 'UnityEngine.InputLegacyModule.dll', 'UnityEngine.IMGUIModule.dll']})
    inputs.update({'AnchorChain.Preloader.dll': preloader, '0Harmony.dll': core / '0Harmony.dll', 'BepInEx.dll': core / 'BepInEx.dll', 'Mono.Cecil.dll': core / 'Mono.Cecil.dll'})
    for name, path in inputs.items():
        if sha(path) != PINS[name]:
            raise SystemExit('Uninspected reference: ' + name)
    original = workshop / '3812461539/plugins/SEST.RuntimeFixes.dll'
    if not original.exists() or sha(original) != '7ba6d6d9c58b6c3db31d731e951ed7ea3979925bdff054c9b92482dbe69c9986':
        # A post-install capture contains the candidate. Match the Roslyn
        # PowerShell builder by checking the preserved original instead.
        original = ROOT / 'integration/runtime-fixes/SEST.RuntimeFixes.dll'
        if not original.exists() or sha(original) != '7ba6d6d9c58b6c3db31d731e951ed7ea3979925bdff054c9b92482dbe69c9986':
            raise SystemExit('Preserved Runtime 1.5.0 provenance does not match.')
    out = a.output.resolve()
    for source in [capture, HERE]:
        if out == source:
            raise SystemExit('Choose a separate build output directory.')
    out.mkdir(parents=True, exist_ok=True)
    generated = out / 'generated'
    generated.mkdir(exist_ok=True)
    # Match Unity's actual Mono profile. The separate netstandard compiler
    # facades cannot resolve Harmony's mscorlib System.Reflection.Emit.Label.
    names = ['mscorlib.dll', 'netstandard.dll', 'System.dll', 'System.Core.dll',
             'System.Xml.dll', 'System.Numerics.dll', 'Seapower-Scripts.dll',
             'Noesis.NoesisGUI.dll', 'UniRx.dll', 'UnityEngine.dll', 'UnityEngine.CoreModule.dll',
             'UnityEngine.IMGUIModule.dll', 'UnityEngine.InputLegacyModule.dll',
             'UnityEngine.ParticleSystemModule.dll',
             'Unity.Entities.dll', 'Unity.Collections.dll', 'Unity.Mathematics.dll']
    references = [managed / n for n in names]
    references += [core / '0Harmony.dll', core / 'BepInEx.dll', core / 'Mono.Cecil.dll', preloader]
    prefix = [a.dotnet, str(a.compiler.resolve()), '-nologo', '-noconfig', '-nostdlib+',
              '-deterministic+', '-optimize+', '-langversion:12']

    def compile(name, sources, anchor=True):
        extra = references + ([out / 'AnchorChain.dll'] if anchor else [])
        args = prefix + ['-target:' + ('exe' if name.endswith('.exe') else 'library'),
                         '-out:' + str(out / name)]
        subprocess.run(args + ['-r:' + str(p) for p in extra] + [str(p) for p in sources], check=True)

    global_usings = generated / 'GlobalUsings.cs'
    global_usings.write_text('global using System;\nglobal using System.IO;\n'
                             'global using System.Linq;\nglobal using System.Collections.Generic;\n')
    version = generated / 'AnchorVersion.cs'
    version.write_text('[assembly:System.Reflection.AssemblyVersion("1.1.0.0")]\n'
                       '[assembly:System.Reflection.AssemblyFileVersion("1.1.0.0")]\n')
    anchor_sources = sorted((HERE.parent / 'beta-anchorchain/source').glob('*.cs'))
    compile('AnchorChain.dll', anchor_sources + [global_usings, version], False)
    compile('SEST.BetaSafeBootstrap.dll', [HERE.parent / 'beta-anchorchain/SEST.BetaSafeBootstrap.cs'], False)
    runtime_sources = sorted((HERE / 'runtime').glob('*.cs'))
    compile('SEST.RuntimeFixes.dll', runtime_sources)
    runtime_hash = sha(out / 'SEST.RuntimeFixes.dll')

    def pins(namespace):
        path = generated / (namespace + '.Pins.cs')
        path.write_text('namespace ' + namespace + ' { internal static class BuildPins {'
                        ' internal const string RuntimeSha256 = "' + runtime_hash + '"; } }\n')
        return path

    compile('SEST.ContactsFix.dll', sorted((HERE / 'ui').glob('*.cs')) + [pins('Sest.UiFixes')])
    compile('SEST.IdentifyDataPaths.dll', list((HERE / 'identify').glob('*.cs')) + [pins('Sest.IdentifyDataPaths')])
    compile('NativeBindingTests.exe', [HERE / 'tests/NativeBindingTests.cs'])
    compile('CatalogueRuntimeTests.exe', [HERE / 'tests/CatalogueRuntimeTests.cs'])
    compile('PathTests.exe', [HERE / 'tests/PathTests.cs'] + list((HERE / 'identify').glob('*.cs')) + [pins('Sest.IdentifyDataPaths')])
    compile('LoaderTests.exe', [HERE / 'tests/LoaderTests.cs'])
    rigging_tests = HERE / 'tests/RiggingObservationTests.cs'
    compile('RiggingObservationTests.exe', [rigging_tests, HERE / 'ui/RiggingObservationWindow.cs'])
    compile('RuntimeParityTests.exe', [HERE / 'tests/RuntimeParityTests.cs'])
    compile('HookTests.exe', [HERE / 'tests/HookTests.cs'])
    compile('AssemblyPolicyTests.exe', [HERE / 'tests/AssemblyPolicyTests.cs'])
    compile('BetaApiTests.exe', sorted((HERE / 'tests').glob('BetaApiTests*.cs')))
    compile('CostRowsTests.exe', [HERE / 'tests/CostRowsTests.cs'])
    compile('WorldOperationsTests.exe', [HERE / 'tests/WorldOperationsTests.cs'])
    compile('WorldBattleFlowTests.exe', [HERE / 'tests/WorldBattleFlowTests.cs'])
    compile('MissionAwardsTests.exe', [HERE / 'tests/MissionAwardsTests.cs'])
    compile('CampaignIntelTests.exe', [HERE / 'tests/CampaignIntelTests.cs', HERE / 'runtime/CampaignIntelPicture.cs'])
    compile('WorldStormsTests.exe', [HERE / 'tests/WorldStormsTests.cs'])
    compile('WorldCommanderBookTests.exe', [HERE / 'tests/WorldCommanderBookTests.cs'])
    compile('WorldRussianNavyTests.exe', [HERE / 'tests/WorldRussianNavyTests.cs'])
    compile('WorldCommandersTests.exe', [HERE / 'tests/WorldCommandersTests.cs'])
    # Stand-in for Pacific 2027's assembly (DynamicCampaignMod.Fork): the
    # world-commanders test reads its portraits in place while it is loaded.
    (generated / 'Pacific2027StandIn.cs').write_text('namespace DynamicCampaignModFork { public static class StandIn {} }\n')
    (out / 'p2027').mkdir(exist_ok=True)
    compile('p2027/DynamicCampaignMod.Fork.dll', [generated / 'Pacific2027StandIn.cs'], False)
    compile('WorldBattleBriefingTests.exe', [HERE / 'tests/WorldBattleBriefingTests.cs'])
    compile('LocalWeatherTests.exe', [HERE / 'tests/LocalWeatherTests.cs', HERE / 'runtime/LocalWeatherPolicy.cs', HERE / 'runtime/StormMapGeometry.cs'])
    compile('SeaIceTests.exe', [HERE / 'tests/SeaIceTests.cs', HERE / 'tests/SeaIceGolden.g.cs', HERE / 'runtime/SeaIceModel.cs',
                                HERE / 'runtime/SeaIceRules.cs', HERE / 'runtime/SeaIceWake.cs', HERE / 'runtime/SeaIceData.g.cs', HERE / 'runtime/SeaIceArcticData.g.cs', HERE / 'runtime/SeaIceAntarcticData.g.cs',
                                HERE / 'runtime/SeaIceMapRules.cs', HERE / 'runtime/CampaignIceRules.cs', HERE / 'runtime/StormMapGeometry.cs'])
    compile('IceFeaturesTests.exe', [HERE / 'tests/IceFeaturesTests.cs', HERE / 'tests/IceFeaturesGolden.g.cs',
                                     HERE / 'runtime/IceFeaturesData.g.cs', HERE / 'runtime/IceShelfRules.cs',
                                     HERE / 'runtime/IcebergField.cs'])
    compile('CampaignIceTests.exe', [HERE / 'tests/CampaignIceTests.cs', HERE / 'runtime/CampaignIceRules.cs', HERE / 'runtime/SeaIceModel.cs',
                                     HERE / 'runtime/SeaIceRules.cs', HERE / 'runtime/SeaIceWake.cs', HERE / 'runtime/SeaIceData.g.cs', HERE / 'runtime/SeaIceArcticData.g.cs', HERE / 'runtime/SeaIceAntarcticData.g.cs'])
    outputs = ['AnchorChain.dll', 'SEST.BetaSafeBootstrap.dll', 'SEST.RuntimeFixes.dll',
               'SEST.ContactsFix.dll', 'SEST.IdentifyDataPaths.dll']
    source_files = runtime_sources + list((HERE / 'ui').glob('*.cs')) + list((HERE / 'identify').glob('*.cs'))
    source_files += anchor_sources + [HERE.parent / 'beta-anchorchain/SEST.BetaSafeBootstrap.cs', Path(__file__)]
    source_files += list((HERE / 'tests').glob('*.cs')) + list((HERE / 'tests').glob('*.ps1'))
    source_files += [ROOT / 'tools/tests/test_rigging_observations.py']
    source_files += [HERE / 'third-party/SeaPowerTopo-LICENSE.txt', ROOT / 'mods-source/3826122523/LICENSE.txt',
                     HERE.parent / 'beta-anchorchain/LICENSE.md']
    source_files += [HERE / 'README.md', HERE / 'R11-PC-TESTS.txt', ROOT / 'tools/capture-beta-references.ps1']
    source_files += [ROOT / 'tools/make_sest_weather.py', ROOT / 'tools/tests/test_make_sest_weather.py', ROOT / 'tools/tests/sest_weather_cases.json']
    source_files += [ROOT / 'integration/world-sandbox/build_battle_briefings.py', ROOT / 'tools/tests/test_battle_briefings.py',
                     ROOT / 'integration/world-sandbox/SEST_World_Campaign/gco_briefing/manifest.json',
                     ROOT / 'integration/world-sandbox/build_gco_commanders.py', ROOT / 'integration/world-sandbox/make_gco_portrait.py',
                     ROOT / 'integration/world-sandbox/cut_gco_sheet.py',
                     ROOT / 'tools/tests/test_gco_commanders.py',
                     ROOT / 'integration/world-sandbox/SEST_World_Campaign/gco_commanders/manifest.json']
    source_files += [ROOT / 'tools/make_sea_ice_data.py', ROOT / 'tools/sea_ice_model.py', ROOT / 'tools/sea_ice_edges.json', ROOT / 'tools/tests/test_sea_ice_model.py']
    # The storm tests' fixture: verify.py's world-placed-storms runs against this sidecar,
    # local-battle-weather loads this campaign.json (DCM's CampaignDefinition.Load: Groups D, E
    # and Red D, the bounds) and its sidecar, and storm-sidecar-builder imports
    # make_test_campaigns.py (HORMUZ_STORM, storm_check).
    source_files += [ROOT / 'integration/test-campaigns/make_test_campaigns.py',
                     ROOT / 'integration/test-campaigns/Test_Campaigns/dynamic_campaigns/sest-test-hormuz-weather/sest-weather.json',
                     ROOT / 'integration/test-campaigns/Test_Campaigns/dynamic_campaigns/sest-test-hormuz-weather/campaign.json']
    source_files += [HERE / 'Install-SEST-Beta.ps1', HERE / 'Repair-SEST-Beta-Startup.ps1', HERE / 'tests/check_runtime_contract.py', HERE / 'runtime_pairing.py', HERE / 'verify.py', HERE / 'package.py']
    manifest = {
        'format': 1, 'status': 'compiled-candidate-needs-pc-gameplay-test',
        'candidate_revision': a.revision,
        'target_game_sha256': PINS['Seapower-Scripts.dll'], 'target_noesis_sha256': PINS['Noesis.NoesisGUI.dll'],
        'runtime_source': 'reconstructed-from-captured-1.5.0; original-project-not-recovered',
        'original_runtime_sha256': sha(original), 'captured_references': PINS,
        'compiler_sha256': sha(a.compiler),
        'files': {n: sha(out / n) for n in outputs},
        'source_files': {p.relative_to(ROOT).as_posix(): sha(p) for p in source_files},
    }
    (out / 'build-receipt.json').write_text(json.dumps(manifest, indent=2) + '\n')
    print('Beta candidate compiled. No game or Workshop files installed.')


if __name__ == '__main__':
    main()
