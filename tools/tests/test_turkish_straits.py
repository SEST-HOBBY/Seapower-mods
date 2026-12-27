import json
import subprocess
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / 'integration/straits'


class TurkishStraitsTests(unittest.TestCase):
    """The traced straits and canals (integration/straits) and the runtime's table of them."""

    def setUp(self):
        self.canals = json.loads((HERE / 'canals.json').read_text(encoding='utf-8'))['passages']
        self.straits = json.loads((HERE / 'straits.json').read_text(encoding='utf-8'))['straits']

    def test_the_runtime_table_is_the_traced_one(self):
        run = subprocess.run([sys.executable, str(HERE / 'build_straits.py'), '--check'], capture_output=True, text=True)
        self.assertEqual(run.returncode, 0, run.stdout + run.stderr)

    def test_water_and_bank_never_share_a_point(self):
        self.assertEqual([s['name'] for s in self.straits], ['Dardanelles', 'Bosporus'])
        for strait in self.straits:
            water = {(x, y) for x, y, _ in strait['water']}
            self.assertFalse(water & {tuple(p) for p in strait['bank']}, strait['name'])
            self.assertTrue(all(-60 <= depth <= -15 for _, _, depth in strait['water']), strait['name'])

    def test_a_deep_channel_runs_from_sea_to_sea(self):
        for strait in self.straits:
            deep = {(x, y) for x, y, depth in strait['water'] if depth <= -40}
            ends = [min(deep, key=lambda p: (p[0] - (lon + 180) * 120) ** 2 + (p[1] - (90 - lat) * 120) ** 2)
                    for lat, lon in (strait['fairway'][0], strait['fairway'][-1])]
            seen, queue = {ends[0]}, [ends[0]]
            while queue:
                x, y = queue.pop()
                for to in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                    if to in deep and to not in seen:
                        seen.add(to)
                        queue.append(to)
            self.assertIn(ends[1], seen, strait['name'])

    def test_a_dug_canal_is_one_channel(self):
        """Panama, Kiel and Corinth are not in the game's terrain: every point is ours."""
        for canal in self.canals:
            water = {(x, y) for x, y, _ in canal['water']}
            self.assertEqual(len(water), len(canal['water']), canal['name'])
            self.assertTrue(all(depth in (-15, -20) for _, _, depth in canal['water']), canal['name'])
            if canal['name'] not in ('Panama Canal', 'Kiel Canal', 'Corinth Canal'):
                continue
            seen, queue = set(), [min(water)]
            while queue:
                x, y = queue.pop()
                if (x, y) in seen:
                    continue
                seen.add((x, y))
                queue += [to for to in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)) if to in water]
            self.assertEqual(seen, water, canal['name'])

    def test_a_battle_has_room_for_ships(self):
        """Points 1/240 degree apart in the game's terrain edits: at every place on a dug canal three abreast or more."""
        for canal in self.canals:
            points = {(x, y) for x, y, _ in canal.get('channel', [])}
            self.assertEqual(len(points), len(canal.get('channel', [])), canal['name'])
            self.assertTrue(all(depth <= -15 for _, _, depth in canal.get('channel', [])), canal['name'])
            if canal['name'] not in ('Suez Canal', 'Panama Canal', 'Kiel Canal', 'Corinth Canal'):
                continue
            near = lambda lat, lon: (round((lon + 180) * 240 - 2), round((90 - lat) * 240 - 2))
            # Both sides of the gate, or of Suez's northern cut, along the canal's own line.
            south, north = {'Suez Canal': (30.65, 31.2), 'Panama Canal': (8.99, 9.1), 'Kiel Canal': (53.93, 54.34), 'Corinth Canal': (37.925, 37.955)}[canal['name']]
            seen = 0
            for (lat1, lon1), (lat2, lon2) in zip(canal['way'], canal['way'][1:]):
                for step in range(201):
                    lat, lon = lat1 + (lat2 - lat1) * step / 200, lon1 + (lon2 - lon1) * step / 200
                    if south < lat < north:
                        seen += 1
                        x, y = near(lat, lon)
                        self.assertGreaterEqual(len(points & {(x + i, y + j) for i in (-1, 0, 1) for j in (-1, 0, 1)}), 5, f"{canal['name']} at {lat:.3f}, {lon:.3f}")
            self.assertGreater(seen, 100, canal['name'])

    def test_the_locks_have_their_published_size(self):
        self.assertEqual({c['name']: c['limit'] for c in self.canals if c.get('limit')},
                         {'Panama Canal': [370.33, 51.25], 'Kiel Canal': [235.5, 32.5], 'Corinth Canal': [0, 17.6]})
        for canal in self.canals:
            if canal.get('limit'):      # the gate lies on the canal's own line, to 0.1 degree
                self.assertTrue(any(abs(lat - canal['gate'][0]) < 0.1 and abs(lon - canal['gate'][1]) < 0.1 for lat, lon in canal['way']), canal['name'])


if __name__ == '__main__':
    unittest.main()
