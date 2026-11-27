# -*- coding: utf-8 -*-
"""GM HTTP contract: single source, server/editor/CLI consistency, body building."""

import importlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Scripts"))
sys.path.insert(0, str(ROOT / "Scripts" / "deploy"))

from _gm_contract import SERVER_SOURCE, check_consistency, load  # noqa: E402

gm = importlib.import_module("gm")


class ContractSourceTests(unittest.TestCase):
    def test_contract_matches_server_editor_and_cli(self):
        self.assertEqual(check_consistency(ROOT), [])

    def test_drift_is_reported(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            contract = load(ROOT)
            contract["actions"].append({"name": "ghost", "path": "/gm/ghost", "kind": "write",
                                        "queued": True, "request": []})
            target = root / "Server" / "Apps" / "GameRoom" / "gm-contract.json"
            target.parent.mkdir(parents=True)
            target.write_text(json.dumps(contract), encoding="utf-8")
            server = root / SERVER_SOURCE
            server.parent.mkdir(parents=True)
            server.write_text('case "/gm/rooms": break;\n', encoding="utf-8")
            violations = check_consistency(root)
        self.assertTrue(any("ghost" in item for item in violations), violations)


class RequestBuilderTests(unittest.TestCase):
    def setUp(self):
        self.contract = load(ROOT)

    def test_rules_flags_from_booleans(self):
        path, body = gm.build_request(self.contract, "rules", no_death=True)
        self.assertEqual(path, "/gm/rules")
        self.assertEqual(body, {"flags": 1})
        _, body = gm.build_request(self.contract, "rules", no_death=True, infinite_ammo=True)
        self.assertEqual(body, {"flags": 3})

    def test_kick_requires_player(self):
        with self.assertRaises(ValueError) as ctx:
            gm.build_request(self.contract, "kick", room="r1")
        self.assertIn("--player", str(ctx.exception))


if __name__ == "__main__":
    unittest.main()
