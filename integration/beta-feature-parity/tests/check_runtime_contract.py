"""Check preservation of Runtime 1.5.0's declared API in the reconstruction.

Requires dnfile. Compiler-generated closures/state machines are excluded; the
intentional F11 field-to-property binding and beta entrypoint retain their API.
This is a metadata/source-coverage check, not a gameplay assertion.
"""
import argparse
import ast
from pathlib import Path
import dnfile

p = argparse.ArgumentParser(description=__doc__)
p.add_argument('captured')
p.add_argument('candidate')
a = p.parse_args()
root = Path(__file__).resolve().parents[3]
tree = ast.parse((root / 'integration/ui-followup/source/verify_capture.py').read_text())
ns = {}
exec(compile(ast.Module(body=[n for n in tree.body if isinstance(n, ast.FunctionDef)
                             and n.name in ['fullname', 'signature']], type_ignores=[]), 'signature', 'exec'), ns)


def inventory(path):
    pe = dnfile.dnPE(path)
    nested = {x.NestedClass.row_index: x.EnclosingClass.row_index for x in pe.net.mdtables.NestedClass}
    def name(index):
        t = pe.net.mdtables.TypeDef.rows[index - 1]
        return name(nested[index]) + '+' + str(t.TypeName) if index in nested else ns['fullname'](t)
    result = {}
    for index, t in enumerate(pe.net.mdtables.TypeDef, 1):
        full = name(index)
        if not full.startswith('Sest.RuntimeFixes.') or '<' in full:
            continue
        result[full] = {str(m.row.Name) + ':' + ns['signature'](pe, m.row.Signature.value)
                        for m in t.MethodList if '<' not in str(m.row.Name)}
    return result


# Internal members whose parameter type was deliberately widened after 1.5.0: each old signature is kept by
# the new one (every old call still compiles and runs). Anything else missing is still a failure.
WIDENED = {
    # fa1e79bf (DCM 1.0.5): a list of reviewed author images instead of one hash.
    ('Sest.RuntimeFixes.PopOutBridge', 'HashMatches:0/0:0x2(System.Reflection.Assembly,0xe)'):
        'HashMatches:0/0:0x2(System.Reflection.Assembly,0xe[])',
    # b8db72d7 (GCO feints): hooks on constructors as well as methods (MethodInfo -> MethodBase).
    ('Sest.RuntimeFixes.Api', 'Postfix:0/0:0x1(System.Reflection.MethodInfo,System.Type,0xe,0xe)'):
        'Postfix:0/0:0x1(System.Reflection.MethodBase,System.Type,0xe,0xe)',
    ('Sest.RuntimeFixes.Api', 'Hooks:0/0:0x1(System.Reflection.MethodInfo,System.Type,0xe,0xe,0xe,0xe,0xe)'):
        'Hooks:0/0:0x1(System.Reflection.MethodBase,System.Type,0xe,0xe,0xe,0xe,0xe)',
    # 1.2.3 (weather data sets): one more option read from sest_runtime.ini, optional in the source.
    ('Sest.RuntimeFixes.MetocService', 'Start:0/0:0x1(System.Reflection.Assembly,0xe,0xe,0xe)'):
        'Start:0/0:0x1(System.Reflection.Assembly,0xe,0xe,0xe,0xe)',
    ('Sest.RuntimeFixes.MissionWeather', 'Start:0/0:0x1(System.Reflection.Assembly,0x2,0xe,0x2)'):
        'Start:0/0:0x1(System.Reflection.Assembly,0x2,0xe,0x2,0x2)',
    # 1.2.3 (compact F11 mission panel): the caller says whether the scope has a compact view.
    # Kept as one method: UI Follow-up's frame diagnostics find Tick by name.
    ('Sest.RuntimeFixes.NativeCombatSurface', 'Tick:0/0:0x1(0x2,0x2,.CostView,0xe,System.Action,0xd)'):
        'Tick:0/0:0x1(0x2,0x2,.CostView,0xe,System.Action,0xd,0x2)',
}

old, new = inventory(a.captured), inventory(a.candidate)
checks = 0
for name, methods in old.items():
    assert name in new, 'Missing Runtime type: ' + name
    checks += 1
    missing = {m for m in methods - new[name] if WIDENED.get((name, m)) not in new[name]}
    assert not missing, 'Missing methods in ' + name + ': ' + str(missing)
    checks += len(methods)
print(f'Runtime API preservation passed: {checks} type/method contracts across {len(old)} types; no gameplay claim.')
