# -*- coding: utf-8 -*-
# Single-source sync & protocol code generator (LiteSim <-> LiteProtocol <-> LiteCodec)
#
# Single source of truth:
#   1. [StateLayer] attributes on LiteSim structs ->
#      - LiteSim/**/*.Sync.g.cs            (MixPublic / MixFull checksum folds)
#      - LiteSim/World/WorldState.Tables.g.cs (CopyTablesTo / ClearAllTables / ClearEntitySlot / ResetCombatRuntimeTables)
#      - LiteCodec/Snapshot/EntitySnapshot.g.cs (EntitySnapshot fields / BitEqual / Capture / ComputeFieldMask / CriticalChanged)
#      - LiteCodec/Snapshot/SnapshotCodec.g.cs  (ToDelta / FromDelta / ActiveActionFromDelta / PackMatch / MatchFromProto / PackPrivate / ApplyPrivate)
#      - battle.proto bidirectional field check (fail-fast on missing wire fields)
#   2. Packages/com.litegame.shared/Runtime/Protocol/packets.json ->
#      - LiteProtocol/PacketType.g.cs      (PacketType enum + PacketChannel / PacketMeta)
#      - LiteCodec/PacketCodec.g.cs        (O(1) MessageParser[256] table + Encode / TryDecode)
#
# Toolbox entry:  python scripts/codegen/toolbox.py sync-code [--check]
# Direct entry:   python scripts/codegen/gen_sync_code.py [--check]

import argparse
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from _codegen import digest_text, info, normalize_eol, repo_root, run_tool, signature

TOOL = 'sync-code'
ROOT = repo_root()

SHARED = 'Packages/com.litegame.shared/Runtime'
PROTO_PATH = f'{SHARED}/Protocol/Proto/battle.proto'
PACKETS_PATH = f'{SHARED}/Protocol/packets.json'

TARGETS = [
    ('EntityState',         f'{SHARED}/Sim/World/EntityState.cs'),
    ('EntityInternalState', f'{SHARED}/Sim/World/EntityInternalState.cs'),
    ('EntityLoadoutState',  f'{SHARED}/Sim/World/EntityLoadoutState.cs'),
    ('MatchState',          f'{SHARED}/Sim/Match/MatchState.cs'),
    ('WeaponState',         f'{SHARED}/Sim/Weapon/WeaponState.cs'),
    ('ActionState',         f'{SHARED}/Sim/Action/ActionState.cs'),
    ('StatusState',         f'{SHARED}/Sim/Status/StatusState.cs'),
    ('BagSlotState',        f'{SHARED}/Sim/Inventory/BagSlotState.cs'),
    ('ItemState',           f'{SHARED}/Sim/World/ItemState.cs'),
    ('ProjectileState',     f'{SHARED}/Sim/World/ProjectileState.cs'),
    ('ZoneState',           f'{SHARED}/Sim/World/ZoneState.cs'),
]

OUTPUTS = {
    'EntityState':         f'{SHARED}/Sim/World/EntityState.Sync.g.cs',
    'EntityInternalState': f'{SHARED}/Sim/World/EntityInternalState.Sync.g.cs',
    'EntityLoadoutState':  f'{SHARED}/Sim/World/EntityLoadoutState.Sync.g.cs',
    'MatchState':          f'{SHARED}/Sim/Match/MatchState.Sync.g.cs',
    'WeaponState':         f'{SHARED}/Sim/Weapon/WeaponState.Sync.g.cs',
    'ActionState':         f'{SHARED}/Sim/Action/ActionState.Sync.g.cs',
    'StatusState':         f'{SHARED}/Sim/Status/StatusState.Sync.g.cs',
    'BagSlotState':        f'{SHARED}/Sim/Inventory/BagSlotState.Sync.g.cs',
    'ItemState':           f'{SHARED}/Sim/World/ItemState.Sync.g.cs',
    'ProjectileState':     f'{SHARED}/Sim/World/ProjectileState.Sync.g.cs',
    'ZoneState':           f'{SHARED}/Sim/World/ZoneState.Sync.g.cs',
}

EXTRA_OUTPUTS = {
    'WorldStateTables':    f'{SHARED}/Sim/World/WorldState.Tables.g.cs',
    'EntitySnapshot':      f'{SHARED}/Codec/Snapshot/EntitySnapshot.g.cs',
    'SnapshotCodec':       f'{SHARED}/Codec/Snapshot/SnapshotCodec.g.cs',
    'BinarySnapshotCodec': f'{SHARED}/Codec/Snapshot/BinarySnapshotCodec.g.cs',
    'PacketType':          f'{SHARED}/Protocol/PacketType.g.cs',
    'PacketCodec':         f'{SHARED}/Codec/PacketCodec.g.cs',
}


def to_snake(name):
    s1 = re.sub(r'(.)([A-Z][a-z]+)', r'\1_\2', name)
    return re.sub(r'([a-z0-9])([A-Z])', r'\1_\2', s1).lower()


def parse_state_layer(text):
    m = re.search(r'StateLayer\.(Public|Private|Internal)', text)
    if not m:
        raise ValueError(f'cannot parse layer from: {text}')
    layer = m.group(1)

    flat = None
    m = re.search(r'flatten:\s*new\[\]\s*\{([^}]*)\}', text)
    if m:
        flat = [p.strip().strip('"') for p in m.group(1).split(',') if p.strip()]

    wire = None
    m = re.search(r'wireType:\s*"([^"]+)"', text)
    if m:
        wire = m.group(1)

    only_slot = -1
    m = re.search(r'onlySlotIndex:\s*(-?\d+)', text)
    if m:
        only_slot = int(m.group(1))

    otherwise = 'Private'
    m = re.search(r'otherwiseLayer:\s*StateLayer\.(\w+)', text)
    if m:
        otherwise = m.group(1)

    sticky = False
    m = re.search(r'sticky:\s*(true|false)', text)
    if m:
        sticky = (m.group(1) == 'true')

    in_checksum = True
    m = re.search(r'inChecksum:\s*(true|false)', text)
    if m:
        in_checksum = (m.group(1) == 'true')

    return {
        'Layer': layer,
        'Flatten': flat,
        'Wire': wire,
        'OnlySlot': only_slot,
        'Otherwise': otherwise,
        'Sticky': sticky,
        'InChecksum': in_checksum,
    }


def struct_fields(file_path, struct_name):
    if not os.path.isfile(file_path):
        raise ValueError(f'source not found: {file_path}')
    with open(file_path, 'r', encoding='utf-8-sig') as f:
        source_lines = f.read().splitlines()

    inside = False
    pending = None
    result = []
    struct_start = re.compile(r'^(public|internal)\s+(partial\s+)?struct\s+' + re.escape(struct_name) + r'\b')
    field_line = re.compile(r'^public\s+([A-Za-z_][\w.]*)\s+([A-Za-z_]\w*)\s*;')

    for raw in source_lines:
        line = raw.strip()
        if not inside:
            if struct_start.match(line):
                inside = True
            continue
        if line == '}':
            break
        if line.startswith('[StateLayer('):
            pending = parse_state_layer(line)
            continue
        if pending is None:
            continue
        m = field_line.match(line)
        if m:
            result.append({'Type': m.group(1), 'Name': m.group(2), **pending})
        pending = None

    if not result:
        raise ValueError(f"no [StateLayer] fields found in struct '{struct_name}' ({file_path})")
    return result


def source_namespace(file_path, struct_name):
    with open(file_path, 'r', encoding='utf-8-sig') as f:
        source = f.read()
    literals_and_comments = r'//[^\r\n]*|/\*.*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\''
    code = re.sub(literals_and_comments,
                  lambda m: re.sub(r'[^\r\n]', ' ', m.group(0)), source, flags=re.S)
    declarations = list(re.finditer(
        r'\bnamespace\s+([A-Za-z_]\w*(?:\s*\.\s*[A-Za-z_]\w*)*)\s*([;{])', code))
    if len(declarations) != 1 or len(re.findall(r'\bnamespace\b', code)) != 1:
        raise ValueError(f'missing, ambiguous or unsupported namespace: {file_path}')
    declaration = declarations[0]
    structs = list(re.finditer(
        r'(?m)^\s*(?:public|internal)\s+(?:partial\s+)?struct\s+' + re.escape(struct_name) + r'\b', code))
    if len(structs) != 1:
        raise ValueError(f'missing or ambiguous struct {struct_name}: {file_path}')
    struct = structs[0]
    depth = 0
    namespace_depth = None
    struct_depth = None
    namespace_end = len(code)
    for index, char in enumerate(code):
        if index == declaration.start():
            namespace_depth = depth
        if index == struct.start():
            struct_depth = depth
        if char == '{':
            depth += 1
        elif char == '}':
            depth -= 1
            if depth < 0:
                raise ValueError(f'unbalanced source braces: {file_path}')
            if declaration.group(2) == '{' and index >= declaration.end() and depth == 0:
                namespace_end = min(namespace_end, index)
    if depth != 0:
        raise ValueError(f'unbalanced source braces: {file_path}')
    expected_depth = 1 if declaration.group(2) == '{' else 0
    if (namespace_depth != 0 or struct_depth != expected_depth
            or not declaration.end() <= struct.start() < namespace_end):
        raise ValueError(f'unsupported namespace scope for struct {struct_name}: {file_path}')
    return re.sub(r'\s+', '', declaration.group(1))


def parse_proto_messages(proto_path):
    with open(proto_path, 'r', encoding='utf-8-sig') as f:
        text = f.read()
    text = re.sub(r'//[^\r\n]*', '', text)
    messages = {}
    current = None
    for line in text.splitlines():
        line = line.strip()
        m = re.match(r'^message\s+(\w+)\s*\{', line)
        if m:
            current = m.group(1)
            messages[current] = set()
            continue
        if current and line == '}':
            current = None
            continue
        if current:
            for fm in re.finditer(r'(?:repeated\s+)?(?:int32|int64|uint32|uint64|float|double|bool|string|bytes|[A-Z]\w*)\s+([a-z_][a-z0-9_]*)\s*=\s*\d+', line):
                messages[current].add(fm.group(1))
    return messages


def mix_call(type_name, value_expr, field_name, wire_type=None):
    scalars = {
        'long': 'MixInt64', 'int': 'MixInt32', 'uint': 'MixUInt32', 'byte': 'MixByte', 'ulong': 'MixUInt64',
        'Int64': 'MixInt64', 'Int32': 'MixInt32', 'UInt32': 'MixUInt32', 'Byte': 'MixByte',
        'Single': 'MixFloat', 'float': 'MixFloat',
        'int32': 'MixInt32', 'uint32': 'MixUInt32', 'int64': 'MixInt64', 'uint64': 'MixUInt64',
    }
    if type_name in scalars:
        return f'h = SimChecksum.{scalars[type_name]}(h, {value_expr});'
    if wire_type == 'int32':
        return f'h = SimChecksum.MixInt32(h, (int){value_expr});'
    if re.search(r'(State|Phase|Kind|Flags|Reason)$', type_name):
        return f'h = SimChecksum.MixByte(h, (byte){value_expr});'
    raise ValueError(f"no mixer for type '{type_name}' on field '{field_name}' -- add a wireType to its [StateLayer]")


def component_type(composite_type, field_name):
    if composite_type == 'SimVector3':
        return 'Single'
    raise ValueError(f"no flatten rule for composite '{composite_type}' on field '{field_name}'")


def write_profile(out, struct_name, method_name, doc, layers, fields,
                  value_expr_prefix='e', slot_expr=None, slot_parm=None):
    out.append(f'        /// <summary>{doc}</summary>')
    if slot_parm:
        sig = f'internal static uint {method_name}(uint h, in {struct_name} {value_expr_prefix}, int {slot_parm})'
    else:
        sig = f'internal static uint {method_name}(uint h, in {struct_name} {value_expr_prefix})'
    out.append(f'        {sig}')
    out.append('        {')

    for f in fields:
        if not f['InChecksum']:
            continue
        effective = f['Layer']

        if f['OnlySlot'] >= 0 and slot_expr:
            in_layers = f['Layer'] in layers
            out_layers = f['Otherwise'] in layers
            if in_layers and out_layers:
                out.append('            ' + mix_call(f['Type'], f'{value_expr_prefix}.{f["Name"]}', f['Name'], f['Wire']))
                continue
            if not in_layers and not out_layers:
                continue
            csharp_slot = slot_expr.lstrip('$')
            cond = f'{csharp_slot} == {f["OnlySlot"]}'
            neg_cond = f'{csharp_slot} != {f["OnlySlot"]}'
            use = cond if in_layers else neg_cond
            out.append(f'            if ({use})')
            out.append('            {')
            out.append('                ' + mix_call(f['Type'], f'{value_expr_prefix}.{f["Name"]}', f['Name'], f['Wire']))
            out.append('            }')
            continue

        if effective not in layers:
            continue

        if f['Flatten']:
            comp = component_type(f['Type'], f['Name'])
            for part in f['Flatten']:
                out.append('            ' + mix_call(comp, f'{value_expr_prefix}.{f["Name"]}.{part}', f['Name']))
            continue

        out.append('            ' + mix_call(f['Type'], f'{value_expr_prefix}.{f["Name"]}', f['Name'], f['Wire']))

    out.append('            return h;')
    out.append('        }')
    out.append('')


def validate_proto_alignment(struct_fields_map, proto_msgs, packets_data):
    match_proto = proto_msgs.get('MatchStateDelta')
    if match_proto is None:
        raise ValueError('battle.proto missing message MatchStateDelta')
    for f in struct_fields_map['MatchState']:
        expected = to_snake(f['Name'])
        if expected not in match_proto:
            raise ValueError(f'proto drift: MatchState.{f["Name"]} -> MatchStateDelta.{expected} missing in battle.proto')

    for pkt in packets_data['packets']:
        if pkt.get('binary'):
            continue
        proto_name = pkt['proto']
        if proto_name not in proto_msgs:
            raise ValueError(f'packets.json drift: packet {pkt["name"]} references missing proto message {proto_name}')


def model_digest(struct_fields_map, packets_raw):
    lines = []
    for name, _src in TARGETS:
        lines.append('struct ' + name)
        for field in struct_fields_map[name]:
            lines.append('%s.%s type=%s layer=%s flatten=%s wire=%s onlySlot=%d otherwise=%s sticky=%s inChecksum=%s' % (
                name, field['Name'], field['Type'], field['Layer'],
                ','.join(field['Flatten'] or ()), field['Wire'] or '',
                field['OnlySlot'], field['Otherwise'], field['Sticky'], field['InChecksum']))
    lines.append('packets:' + digest_text(packets_raw))
    return digest_text('\n'.join(lines))


def build_world_tables(head):
    lines = head + [
        '',
        'using System;',
        'using LiteSim.Pipeline;',
        '',
        'namespace LiteSim.World',
        '{',
        '    public sealed partial class WorldState',
        '    {',
        '        /// <summary>全表深拷（供 CopyTo 调用，单源维护表清单）。</summary>',
        '        private void CopyTablesTo(WorldState dst)',
        '        {',
        '            Array.Copy(Entities, dst.Entities, Entities.Length);',
        '            Array.Copy(Internals, dst.Internals, Internals.Length);',
        '            Array.Copy(Loadouts, dst.Loadouts, Loadouts.Length);',
        '            Array.Copy(AliveBitmap, dst.AliveBitmap, AliveBitmap.Length);',
        '            Array.Copy(Globals, dst.Globals, Globals.Length);',
        '            Array.Copy(CustomData, dst.CustomData, CustomData.Length);',
        '            Array.Copy(Weapons, dst.Weapons, Weapons.Length);',
        '            Array.Copy(Actions, dst.Actions, Actions.Length);',
        '            Array.Copy(Status, dst.Status, Status.Length);',
        '            Array.Copy(MatchBag, dst.MatchBag, MatchBag.Length);',
        '            Array.Copy(Resources, dst.Resources, Resources.Length);',
        '            Array.Copy(Items, dst.Items, Items.Length);',
        '            Array.Copy(Projectiles, dst.Projectiles, Projectiles.Length);',
        '            Array.Copy(Zones, dst.Zones, Zones.Length);',
        '            Array.Copy(SpreadBloom, dst.SpreadBloom, SpreadBloom.Length);',
        '        }',
        '',
        '        /// <summary>清空全部世界表（全量快照重建前调用）。</summary>',
        '        public void ClearAllTables()',
        '        {',
        '            Array.Clear(AliveBitmap, 0, AliveBitmap.Length);',
        '            Array.Clear(Entities, 0, Entities.Length);',
        '            Array.Clear(Internals, 0, Internals.Length);',
        '            Array.Clear(Loadouts, 0, Loadouts.Length);',
        '            Array.Clear(Globals, 0, Globals.Length);',
        '            Array.Clear(CustomData, 0, CustomData.Length);',
        '            Array.Clear(Weapons, 0, Weapons.Length);',
        '            Array.Clear(Actions, 0, Actions.Length);',
        '            Array.Clear(Status, 0, Status.Length);',
        '            Array.Clear(MatchBag, 0, MatchBag.Length);',
        '            Array.Clear(Resources, 0, Resources.Length);',
        '            Array.Clear(Items, 0, Items.Length);',
        '            Array.Clear(Projectiles, 0, Projectiles.Length);',
        '            Array.Clear(Zones, 0, Zones.Length);',
        '            Array.Clear(SpreadBloom, 0, SpreadBloom.Length);',
        '            Match = default;',
        '        }',
        '',
        '        /// <summary>清空单个实体槽位的全部表行（Despawn 调用）。</summary>',
        '        private void ClearEntitySlot(int slotIndex)',
        '        {',
        '            Entities[slotIndex] = default;',
        '            Internals[slotIndex] = default;',
        '            Loadouts[slotIndex] = default;',
        '            ResetCombatRuntimeTables(slotIndex);',
        '            Array.Clear(MatchBag, slotIndex * SimConstants.MatchBagSlotsPerEntity, SimConstants.MatchBagSlotsPerEntity);',
        '            Items[slotIndex] = default;',
        '            Projectiles[slotIndex] = default;',
        '            Zones[slotIndex] = default;',
        '        }',
        '',
        '        /// <summary>重置单槽战斗运行态（死亡/复活/热身切赛调用，保留局内包与配装记忆）。</summary>',
        '        private void ResetCombatRuntimeTables(int slotIndex)',
        '        {',
        '            Array.Clear(Weapons, slotIndex * SimConstants.WeaponSlotsPerEntity, SimConstants.WeaponSlotsPerEntity);',
        '            Array.Clear(Actions, slotIndex * SimConstants.ActionSlotsPerEntity, SimConstants.ActionSlotsPerEntity);',
        '            Array.Clear(Status, slotIndex * SimConstants.StatusSlotsPerEntity, SimConstants.StatusSlotsPerEntity);',
        '            Resources[slotIndex] = 0;',
        '            SpreadBloom[slotIndex] = 0;',
        '            Array.Clear(CustomData, slotIndex * SimConstants.CustomBytesPerEntity, SimConstants.CustomBytesPerEntity);',
        '        }',
        '    }',
        '}',
    ]
    return '\r\n'.join(lines) + '\r\n'


def build_entity_snapshot(head, struct_fields_map):
    pub_fields = [f for f in struct_fields_map['EntityState'] if f['Layer'] == 'Public']
    lines = head + [
        '',
        'using LiteSim.Action;',
        'using LiteSim.Determinism;',
        'using LiteSim.Pipeline;',
        'using LiteSim.World;',
        '',
        'namespace LiteCodec.Snapshot',
        '{',
        '    /// <summary>单实体公开快照摘要（由 [StateLayer(Public)] 单源生成）。</summary>',
        '    public partial struct EntitySnapshot',
        '    {',
    ]
    for f in pub_fields:
        lines.append(f'        public {f["Type"]} {f["Name"]};')
    lines.extend([
        '        public int ActionId;',
        '        public int ActionStartFrame;',
        '        public ActionPhase ActionPhase;',
        '',
        '        /// <summary>与另一摘要逐字段位级相等。</summary>',
        '        public static bool BitEqual(in EntitySnapshot a, in EntitySnapshot b)',
        '        {',
        '            return ComputeFieldMask(in a, in b) == 0u; // lint-allow R3（整型位掩码判零）',
        '        }',
        '',
        '        /// <summary>计算字段级脏位掩码（bit i = 第 i 个公开字段变化；供增量差分与零分配编码使用）。</summary>',
        '        public static uint ComputeFieldMask(in EntitySnapshot a, in EntitySnapshot b)',
        '        {',
        '            uint mask = 0u;',
    ])
    bit = 0
    for f in pub_fields:
        n = f['Name']
        if f['Type'] == 'SimVector3':
            cond = f'!BitMath.Equal(a.{n}.X, b.{n}.X) || !BitMath.Equal(a.{n}.Y, b.{n}.Y) || !BitMath.Equal(a.{n}.Z, b.{n}.Z)'
        elif f['Type'] == 'float':
            cond = f'!BitMath.Equal(a.{n}, b.{n})'
        else:
            cond = f'a.{n} != b.{n} /* lint-allow R3 */'
        lines.append(f'            if ({cond}) mask |= 1u << {bit};')
        bit += 1
    lines.append(f'            if (a.ActionId != b.ActionId /* lint-allow R3 */) mask |= 1u << {bit};')
    bit += 1
    lines.append(f'            if (a.ActionStartFrame != b.ActionStartFrame /* lint-allow R3 */) mask |= 1u << {bit};')
    bit += 1
    lines.append(f'            if (a.ActionPhase != b.ActionPhase /* lint-allow R3 */) mask |= 1u << {bit};')
    bit += 1
    lines.extend([
        '            return mask;',
        '        }',
        '',
        f'        /// <summary>全字段置位掩码（共 {bit} 个逻辑字段）。</summary>',
        f'        public const uint AllFieldsMask = (1u << {bit}) - 1u;',
        '',
        '        /// <summary>关键状态（标注 sticky: true）是否变化。</summary>',
        '        public static bool CriticalChanged(in EntitySnapshot a, in EntitySnapshot b)',
        '        {',
    ])
    sticky_exprs = [f'a.{f["Name"]} != b.{f["Name"]}' for f in pub_fields if f['Sticky']]
    lines.append('            return ' + ' || '.join(sticky_exprs) + '; // lint-allow R3（整型关键字段判等）')
    lines.extend([
        '        }',
        '',
        '        /// <summary>从世界状态采集单槽公开摘要。</summary>',
        '        public static EntitySnapshot Capture(in WorldState s, int slot)',
        '        {',
        '            ref EntityState e = ref s.Entities[slot];',
        '            ref ActionState a = ref s.Actions[slot * SimConstants.ActionSlotsPerEntity];',
        '            EntitySnapshot entry;',
    ])
    for f in pub_fields:
        lines.append(f'            entry.{f["Name"]} = e.{f["Name"]};')
    lines.extend([
        '            entry.ActionId = a.ActionId;',
        '            entry.ActionStartFrame = a.StartFrame;',
        '            entry.ActionPhase = a.Phase;',
        '            return entry;',
        '        }',
        '    }',
        '}',
    ])
    return '\r\n'.join(lines) + '\r\n'


def build_snapshot_codec(head, struct_fields_map):
    match_fields = struct_fields_map['MatchState']
    lines = head + [
        '',
        'using LiteSim.Match;',
        'using LiteSim.World;',
        'using Proto = LiteProtocol.Proto;',
        '',
        'namespace LiteCodec.Snapshot',
        '{',
        '    /// <summary>控制面 MatchStateDelta 编解码（StartGame 规则下发专用；热路径快照走 BinarySnapshotCodec）。</summary>',
        '    public static partial class SnapshotCodec',
        '    {',
        '        public static Proto.MatchStateDelta PackMatch(WorldState s) => PackMatch(s.Match);',
        '',
        '        public static Proto.MatchStateDelta PackMatch(in MatchState match)',
        '        {',
        '            return new Proto.MatchStateDelta',
        '            {',
    ]
    for f in match_fields:
        n = f['Name']
        expr = f'(int)match.{n}' if f['Type'] == 'MatchEndReason' else f'match.{n}'
        lines.append(f'                {n} = {expr},')
    lines.extend([
        '            };',
        '        }',
        '',
        '        public static MatchState MatchFromProto(Proto.MatchStateDelta d)',
        '        {',
        '            return new MatchState',
        '            {',
    ])
    for f in match_fields:
        n = f['Name']
        expr = f'(MatchEndReason)d.{n}' if f['Type'] == 'MatchEndReason' else f'd.{n}'
        lines.append(f'                {n} = {expr},')
    lines.extend([
        '            };',
        '        }',
        '    }',
        '}',
    ])
    return '\r\n'.join(lines) + '\r\n'


def _bin_write_stmt(type_name, expr):
    if type_name == 'SimVector3':
        return f'w.WriteVector3(in {expr});'
    if type_name == 'float':
        return f'w.WriteFloat({expr});'
    if type_name == 'long':
        return f'w.WriteInt64({expr});'
    if type_name == 'ulong':
        return f'w.WriteUInt64({expr});'
    if type_name == 'int':
        return f'w.WriteInt32({expr});'
    if type_name == 'uint':
        return f'w.WriteUInt32({expr});'
    if type_name == 'byte':
        return f'w.WriteByte({expr});'
    return f'w.WriteInt32((int){expr});'


def _bin_read_stmt(type_name, target_expr):
    if type_name == 'SimVector3':
        return f'if (!r.TryReadVector3(out {target_expr})) return false;'
    if type_name == 'float':
        return f'if (!r.TryReadFloat(out {target_expr})) return false;'
    if type_name == 'long':
        return f'if (!r.TryReadInt64(out {target_expr})) return false;'
    if type_name == 'ulong':
        return f'if (!r.TryReadUInt64(out {target_expr})) return false;'
    if type_name == 'int':
        return f'if (!r.TryReadInt32(out {target_expr})) return false;'
    if type_name == 'uint':
        return f'if (!r.TryReadUInt32(out {target_expr})) return false;'
    if type_name == 'byte':
        return f'if (!r.TryReadByte(out {target_expr})) return false;'
    return f'{{ if (!r.TryReadInt32(out int _v)) return false; {target_expr} = ({type_name})_v; }}'


def build_binary_snapshot_codec(head, struct_fields_map):
    pub_fields = [f for f in struct_fields_map['EntityState'] if f['Layer'] == 'Public']
    match_fields = struct_fields_map['MatchState']
    lines = head + [
        '',
        'using LiteCodec.Binary;',
        'using LiteSim.Action;',
        'using LiteSim.Determinism;',
        'using LiteSim.Inventory;',
        'using LiteSim.Match;',
        'using LiteSim.Pipeline;',
        'using LiteSim.Status;',
        'using LiteSim.Weapon;',
        'using LiteSim.World;',
        '',
        'namespace LiteCodec.Snapshot',
        '{',
        '    /// <summary>热路径紧凑二进制字段级差分编解码器（由 [StateLayer] 单源生成，运行期零分配）。</summary>',
        '    public static class BinarySnapshotCodec',
        '    {',
        '        public static void WriteEntityDelta(BinaryBufferWriter w, int slot, uint fieldMask, uint slotChecksum, in EntitySnapshot s)',
        '        {',
        '            w.WriteUInt16((ushort)slot);',
        '            w.WriteUInt32(fieldMask);',
        '            w.WriteUInt32(slotChecksum);',
    ]
    bit = 0
    for f in pub_fields:
        lines.append(f'            if ((fieldMask & (1u << {bit})) != 0u) {_bin_write_stmt(f["Type"], "s." + f["Name"])}')
        bit += 1
    lines.append(f'            if ((fieldMask & (1u << {bit})) != 0u) w.WriteInt32(s.ActionId);')
    bit += 1
    lines.append(f'            if ((fieldMask & (1u << {bit})) != 0u) w.WriteInt32(s.ActionStartFrame);')
    bit += 1
    lines.append(f'            if ((fieldMask & (1u << {bit})) != 0u) w.WriteByte((byte)s.ActionPhase);')
    lines.extend([
        '        }',
        '',
        '        public static bool TryReadEntityDelta(ref BinaryBufferReader r, out int slot, out uint fieldMask, out uint slotChecksum, ref EntitySnapshot dst)',
        '        {',
        '            slot = 0; fieldMask = 0u; slotChecksum = 0u;',
        '            if (!r.TryReadUInt16(out ushort rawSlot)) return false;',
        '            if (!r.TryReadUInt32(out fieldMask)) return false;',
        '            if (!r.TryReadUInt32(out slotChecksum)) return false;',
        '            slot = rawSlot;',
    ])
    bit = 0
    for f in pub_fields:
        lines.append(f'            if ((fieldMask & (1u << {bit})) != 0u) {_bin_read_stmt(f["Type"], "dst." + f["Name"])}')
        bit += 1
    lines.append(f'            if ((fieldMask & (1u << {bit})) != 0u) {{ if (!r.TryReadInt32(out dst.ActionId)) return false; }}')
    bit += 1
    lines.append(f'            if ((fieldMask & (1u << {bit})) != 0u) {{ if (!r.TryReadInt32(out dst.ActionStartFrame)) return false; }}')
    bit += 1
    lines.append(f'            if ((fieldMask & (1u << {bit})) != 0u) {{ if (!r.TryReadByte(out byte _ap)) return false; dst.ActionPhase = (ActionPhase)_ap; }}')
    lines.extend([
        '            return true;',
        '        }',
        '',
        '        public static void ApplyEntitySnapshotToWorld(in EntitySnapshot s, WorldState dst, int slot)',
        '        {',
        '            ref EntityState e = ref dst.Entities[slot];',
    ])
    for f in pub_fields:
        lines.append(f'            e.{f["Name"]} = s.{f["Name"]};')
    lines.extend([
        '            ref ActionState a = ref dst.Actions[slot * SimConstants.ActionSlotsPerEntity];',
        '            a.ActionId = s.ActionId;',
        '            a.StartFrame = s.ActionStartFrame;',
        '            a.Phase = s.ActionPhase;',
        '        }',
        '',
        '        public static uint ComputeMatchFieldMask(in MatchState a, in MatchState b)',
        '        {',
        '            uint mask = 0u;',
    ])
    mbit = 0
    for f in match_fields:
        lines.append(f'            if (a.{f["Name"]} != b.{f["Name"]} /* lint-allow R3 */) mask |= 1u << {mbit};')
        mbit += 1
    lines.extend([
        '            return mask;',
        '        }',
        '',
        f'        public const uint AllMatchFieldsMask = (1u << {mbit}) - 1u;',
        '',
        '        public static void WriteMatchDelta(BinaryBufferWriter w, uint mask, in MatchState m)',
        '        {',
        '            w.WriteUInt32(mask);',
    ])
    mbit = 0
    for f in match_fields:
        lines.append(f'            if ((mask & (1u << {mbit})) != 0u) {_bin_write_stmt(f["Type"], "m." + f["Name"])}')
        mbit += 1
    lines.extend([
        '        }',
        '',
        '        public static bool TryReadMatchDelta(ref BinaryBufferReader r, ref MatchState dst)',
        '        {',
        '            if (!r.TryReadUInt32(out uint mask)) return false;',
    ])
    mbit = 0
    for f in match_fields:
        lines.append(f'            if ((mask & (1u << {mbit})) != 0u) {_bin_read_stmt(f["Type"], "dst." + f["Name"])}')
        mbit += 1
    lines.extend([
        '            return true;',
        '        }',
        '',
        '        public static bool WritePrivateState(BinaryBufferWriter w, WorldState s, long entityId)',
        '        {',
        '            if (!s.TryResolve(entityId, out int slot)) return false;',
        '            w.WriteInt64(entityId);',
        '            w.WriteInt32(s.Resources[slot]);',
        '            ref EntityLoadoutState lo = ref s.Loadouts[slot];',
        '            w.WriteInt32(lo.PrimaryWeaponId);',
        '            w.WriteInt32(lo.SecondaryWeaponId);',
        '            int wbase = slot * SimConstants.WeaponSlotsPerEntity;',
        '            for (int i = 0; i < SimConstants.WeaponSlotsPerEntity; i++)',
        '            {',
        '                ref WeaponState ws = ref s.Weapons[wbase + i];',
        '                w.WriteInt32(ws.WeaponDefId);',
        '                w.WriteInt32(ws.MagAmmo);',
        '                w.WriteInt32(ws.ReserveAmmo);',
        '                w.WriteByte((byte)ws.State);',
        '                w.WriteInt32(ws.NextFireFrame);',
        '                w.WriteInt32(ws.ReloadEndFrame);',
        '                w.WriteInt32(ws.EquipEndFrame);',
        '                w.WriteInt32(ws.ShotSeq);',
        '            }',
        '            int abase = slot * SimConstants.ActionSlotsPerEntity;',
        '            for (int a = 1; a < SimConstants.ActionSlotsPerEntity; a++)',
        '            {',
        '                ref ActionState act = ref s.Actions[abase + a];',
        '                w.WriteInt32(act.ActionId);',
        '                w.WriteInt32(act.CooldownEnd);',
        '                w.WriteInt32(act.Charges);',
        '            }',
        '            int sbase = slot * SimConstants.StatusSlotsPerEntity;',
        '            for (int i = 0; i < SimConstants.StatusSlotsPerEntity; i++)',
        '            {',
        '                ref StatusState st = ref s.Status[sbase + i];',
        '                w.WriteInt32(st.EffectId);',
        '                w.WriteInt32(st.EndFrame);',
        '                w.WriteInt32(st.Param);',
        '            }',
        '            int bbase = slot * SimConstants.MatchBagSlotsPerEntity;',
        '            for (int i = 0; i < SimConstants.MatchBagSlotsPerEntity; i++)',
        '            {',
        '                ref BagSlotState bg = ref s.MatchBag[bbase + i];',
        '                w.WriteInt32(bg.ItemDefId);',
        '                w.WriteInt32(bg.Count);',
        '                w.WriteInt32(bg.QuickSlot);',
        '            }',
        '            return true;',
        '        }',
        '',
        '        public static bool TryReadPrivateState(ref BinaryBufferReader r, WorldState dst)',
        '        {',
        '            if (!r.TryReadInt64(out long entityId)) return false;',
        '            if (!r.TryReadInt32(out int resource)) return false;',
        '            if (!r.TryReadInt32(out int primaryId)) return false;',
        '            if (!r.TryReadInt32(out int secondaryId)) return false;',
        '            bool valid = dst.TryResolve(entityId, out int slot);',
        '            if (valid)',
        '            {',
        '                dst.Resources[slot] = resource;',
        '                dst.Loadouts[slot].PrimaryWeaponId = primaryId;',
        '                dst.Loadouts[slot].SecondaryWeaponId = secondaryId;',
        '            }',
        '            int wbase = valid ? slot * SimConstants.WeaponSlotsPerEntity : 0;',
        '            for (int i = 0; i < SimConstants.WeaponSlotsPerEntity; i++)',
        '            {',
        '                if (!r.TryReadInt32(out int wDef) || !r.TryReadInt32(out int mag) || !r.TryReadInt32(out int res) || !r.TryReadByte(out byte wst)',
        '                    || !r.TryReadInt32(out int nf) || !r.TryReadInt32(out int re) || !r.TryReadInt32(out int ee) || !r.TryReadInt32(out int sq)) return false;',
        '                if (valid)',
        '                {',
        '                    dst.Weapons[wbase + i] = new WeaponState',
        '                    {',
        '                        WeaponDefId = wDef, MagAmmo = mag, ReserveAmmo = res, State = (WeaponPhase)wst,',
        '                        NextFireFrame = nf, ReloadEndFrame = re, EquipEndFrame = ee, ShotSeq = sq,',
        '                    };',
        '                }',
        '            }',
        '            int abase = valid ? slot * SimConstants.ActionSlotsPerEntity : 0;',
        '            for (int a = 1; a < SimConstants.ActionSlotsPerEntity; a++)',
        '            {',
        '                if (!r.TryReadInt32(out int aid) || !r.TryReadInt32(out int cd) || !r.TryReadInt32(out int ch)) return false;',
        '                if (valid)',
        '                {',
        '                    ref ActionState act = ref dst.Actions[abase + a];',
        '                    act.ActionId = aid; act.CooldownEnd = cd; act.Charges = ch;',
        '                }',
        '            }',
        '            int sbase = valid ? slot * SimConstants.StatusSlotsPerEntity : 0;',
        '            for (int i = 0; i < SimConstants.StatusSlotsPerEntity; i++)',
        '            {',
        '                if (!r.TryReadInt32(out int eid) || !r.TryReadInt32(out int ef) || !r.TryReadInt32(out int pm)) return false;',
        '                if (valid) dst.Status[sbase + i] = new StatusState { EffectId = eid, EndFrame = ef, Param = pm };',
        '            }',
        '            int bbase = valid ? slot * SimConstants.MatchBagSlotsPerEntity : 0;',
        '            for (int i = 0; i < SimConstants.MatchBagSlotsPerEntity; i++)',
        '            {',
        '                if (!r.TryReadInt32(out int iid) || !r.TryReadInt32(out int cnt) || !r.TryReadInt32(out int qs)) return false;',
        '                if (valid) dst.MatchBag[bbase + i] = new BagSlotState { ItemDefId = iid, Count = cnt, QuickSlot = qs };',
        '            }',
        '            return true;',
        '        }',
        '',
        '        public static void CopyPrivateAndMatch(WorldState src, WorldState dst, long localEntityId)',
        '        {',
        '            dst.Match = src.Match;',
        '            if (localEntityId == 0L || !src.TryResolve(localEntityId, out int srcSlot) || !dst.TryResolve(localEntityId, out int dstSlot)) return;',
        '            dst.Resources[dstSlot] = src.Resources[srcSlot];',
        '            dst.Loadouts[dstSlot] = src.Loadouts[srcSlot];',
        '            System.Array.Copy(src.Weapons, srcSlot * SimConstants.WeaponSlotsPerEntity, dst.Weapons, dstSlot * SimConstants.WeaponSlotsPerEntity, SimConstants.WeaponSlotsPerEntity);',
        '            for (int a = 1; a < SimConstants.ActionSlotsPerEntity; a++)',
        '                dst.Actions[dstSlot * SimConstants.ActionSlotsPerEntity + a] = src.Actions[srcSlot * SimConstants.ActionSlotsPerEntity + a];',
        '            System.Array.Copy(src.Status, srcSlot * SimConstants.StatusSlotsPerEntity, dst.Status, dstSlot * SimConstants.StatusSlotsPerEntity, SimConstants.StatusSlotsPerEntity);',
        '            System.Array.Copy(src.MatchBag, srcSlot * SimConstants.MatchBagSlotsPerEntity, dst.MatchBag, dstSlot * SimConstants.MatchBagSlotsPerEntity, SimConstants.MatchBagSlotsPerEntity);',
        '        }',
        '    }',
        '}',
    ])
    return '\r\n'.join(lines) + '\r\n'


def build_packet_type(head, packets_data):
    lines = head + [
        '',
        'namespace LiteProtocol',
        '{',
        '    /// <summary>信封分帧包类型（由 packets.json 单源生成；线格式 [1B PacketType][payload]）。</summary>',
        '    public enum PacketType : byte',
        '    {',
        '        None = 0,',
    ]
    for p in packets_data['packets']:
        lines.append(f'        {p["name"]} = {p["id"]},')
    lines.extend([
        '    }',
        '',
        '    /// <summary>包默认传输通道（由 packets.json 生成）。</summary>',
        '    public static class PacketMeta',
        '    {',
        '        private static readonly bool[] ReliableById = BuildReliableTable();',
        '',
        '        public static bool IsReliable(PacketType type) => ReliableById[(byte)type];',
        '',
        '        private static bool[] BuildReliableTable()',
        '        {',
        '            var table = new bool[256];',
    ])
    for p in packets_data['packets']:
        if p['channel'] == 'Reliable':
            lines.append(f'            table[{p["id"]}] = true;')
    lines.extend([
        '            return table;',
        '        }',
        '    }',
        '}',
    ])
    return '\r\n'.join(lines) + '\r\n'


def build_packet_codec(head, packets_data):
    lines = head + [
        '',
        'using System;',
        'using Google.Protobuf;',
        'using LiteProtocol;',
        'using Proto = LiteProtocol.Proto;',
        '',
        'namespace LiteCodec',
        '{',
        '    /// <summary>信封编解码（由 packets.json 生成 O(1) MessageParser 路由表）。</summary>',
        '    public static class PacketCodec',
        '    {',
        '        private static readonly MessageParser[] Parsers = BuildParsers();',
        '',
        '        private static MessageParser[] BuildParsers()',
        '        {',
        '            var table = new MessageParser[256];',
    ]
    for p in packets_data['packets']:
        if p.get('binary'):
            continue
        lines.append(f'            table[(byte)PacketType.{p["name"]}] = Proto.{p["proto"]}.Parser;')
    lines.extend([
        '            return table;',
        '        }',
        '',
        '        public static bool IsBinaryPacket(PacketType type) => type == PacketType.StateSnapshot;',
        '',
        '        public static byte[] Encode(PacketType type, IMessage message)',
        '        {',
        '            byte[] payload = message.ToByteArray();',
        '            byte[] packet = new byte[1 + payload.Length];',
        '            packet[0] = (byte)type;',
        '            Buffer.BlockCopy(payload, 0, packet, 1, payload.Length);',
        '            return packet;',
        '        }',
        '',
        '        public static bool TryDecode(ArraySegment<byte> data, out PacketType type, out IMessage message)',
        '        {',
        '            type = PacketType.None;',
        '            message = null;',
        '            if (data.Count < 1) return false;',
        '',
        '            byte rawType = data.Array[data.Offset];',
        '            type = (PacketType)rawType;',
        '            MessageParser parser = Parsers[rawType];',
        '            if (parser == null) return false;',
        '',
        '            try',
        '            {',
        '                message = parser.ParseFrom(data.Array, data.Offset + 1, data.Count - 1);',
        '                return true;',
        '            }',
        '            catch (InvalidProtocolBufferException)',
        '            {',
        '                return false;',
        '            }',
        '        }',
        '    }',
        '}',
    ])
    return '\r\n'.join(lines) + '\r\n'


def build():
    struct_fields_map = {}
    namespace_map = {}
    for name, src in TARGETS:
        source = os.path.join(ROOT, *src.split('/'))
        struct_fields_map[name] = struct_fields(source, name)
        namespace_map[name] = source_namespace(source, name)

    packets_abs = os.path.join(ROOT, *PACKETS_PATH.split('/'))
    with open(packets_abs, 'r', encoding='utf-8-sig') as f:
        packets_raw = f.read()
    packets_data = json.loads(packets_raw)

    proto_abs = os.path.join(ROOT, *PROTO_PATH.split('/'))
    if os.path.isfile(proto_abs):
        proto_msgs = parse_proto_messages(proto_abs)
        validate_proto_alignment(struct_fields_map, proto_msgs, packets_data)

    digest = model_digest(struct_fields_map, packets_raw)
    head = signature(TOOL, '%d structs + packets.json' % len(TARGETS), digest)

    outputs = {}
    for name, _src in TARGETS:
        out = list(head) + [
            '', 'using LiteSim.Determinism;', '', f'namespace {namespace_map[name]}', '{',
        ]
        flds = struct_fields_map[name]
        out.append(f'    public partial struct {name}')
        out.append('    {')

        if name in ('EntityState', 'MatchState', 'ItemState', 'ProjectileState', 'ZoneState'):
            write_profile(out, name, 'MixPublic',
                          'Public-profile checksum fold (order = field declaration order).',
                          ['Public'], flds)
            write_profile(out, name, 'MixFull',
                          'Full-profile fold (ordered by enum value; iterates all sub-slots).',
                          ['Public', 'Private', 'Internal'], flds)
        elif name == 'ActionState':
            write_profile(out, name, 'MixPublic',
                          'Public-profile fold for one sub-slot (0 = action summary; 1..3 contribute nothing).',
                          ['Public'], flds, value_expr_prefix='a', slot_expr='$slot', slot_parm='slot')
            write_profile(out, name, 'MixFull',
                          'Full-profile fold for one sub-slot (all deterministic fields).',
                          ['Public', 'Private', 'Internal'], flds, value_expr_prefix='a', slot_expr='$slot', slot_parm='slot')
        else:
            write_profile(out, name, 'MixFull',
                          'Full-profile fold for one element (all deterministic fields).',
                          ['Public', 'Private', 'Internal'], flds, value_expr_prefix='a')

        out.append('    }')
        out.append('')
        out.append('}')
        outputs[OUTPUTS[name]] = '\r\n'.join(out) + '\r\n'

    outputs[EXTRA_OUTPUTS['WorldStateTables']] = build_world_tables(head)
    outputs[EXTRA_OUTPUTS['EntitySnapshot']] = build_entity_snapshot(head, struct_fields_map)
    outputs[EXTRA_OUTPUTS['SnapshotCodec']] = build_snapshot_codec(head, struct_fields_map)
    outputs[EXTRA_OUTPUTS['BinarySnapshotCodec']] = build_binary_snapshot_codec(head, struct_fields_map)
    outputs[EXTRA_OUTPUTS['PacketType']] = build_packet_type(head, packets_data)
    outputs[EXTRA_OUTPUTS['PacketCodec']] = build_packet_codec(head, packets_data)
    return outputs


def path_report():
    inputs = [source.replace('\\', '/') for _name, source in TARGETS] + [PACKETS_PATH, PROTO_PATH]
    all_outputs = list(OUTPUTS.values()) + list(EXTRA_OUTPUTS.values())
    return ([{'path': p, 'kind': 'input'} for p in inputs]
            + [{'path': p, 'kind': 'output'} for p in all_outputs])


def parse_args(argv=None):
    parser = argparse.ArgumentParser(
        prog='gen_sync_code.py',
        description='Generate checksum, WorldState tables, snapshot codec and packet router from single sources.',
    )
    parser.add_argument('--check', action='store_true',
                        help='verify the checked-in artifacts are up to date')
    return parser.parse_args(argv)


def main(argv=None):
    args = parse_args(argv)
    outputs = build()
    stale = False
    for rel, new in outputs.items():
        path = os.path.join(ROOT, *rel.split('/'))
        old = open(path, 'r', encoding='utf-8-sig', newline='').read() if os.path.isfile(path) else ''
        if args.check:
            current = bool(old) and normalize_eol(new) == normalize_eol(old)
            info(TOOL, ('CHECK OK: ' if current else 'STALE: ') + rel)
            stale = stale or not current
            continue
        if old == new:
            info(TOOL, 'up to date: ' + rel)
            continue
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, 'w', encoding='utf-8', newline='') as stream:
            stream.write(new)
        info(TOOL, 'generated: ' + rel)
    return 1 if stale else 0


if __name__ == '__main__':
    run_tool(TOOL, main)
