// server/tests/roles.test.js
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { assignRoles, POSITIONS } from '../src/matchmaking/RoleAssigner.js';

test('first-choice preferences are honored when unique', () => {
  const r = assignRoles([
    { playerId: 'a', prefs: ['mid'] },
    { playerId: 'b', prefs: ['jungle'] },
    { playerId: 'c', prefs: ['roam'] },
  ]);
  assert.equal(r.a, 'mid');
  assert.equal(r.b, 'jungle');
  assert.equal(r.c, 'roam');
});

test('every player gets a distinct valid position', () => {
  const team = ['a', 'b', 'c', 'd', 'e'].map((id) => ({ playerId: id, prefs: [] }));
  const r = assignRoles(team);
  const assigned = Object.values(r);
  assert.equal(assigned.length, 5);
  assert.equal(new Set(assigned).size, 5, 'no duplicate positions');
  for (const pos of assigned) assert.ok(POSITIONS.includes(pos));
});

test('conflicts fall back to open positions', () => {
  const r = assignRoles([
    { playerId: 'a', prefs: ['mid'] },
    { playerId: 'b', prefs: ['mid'] },
  ]);
  assert.equal(r.a, 'mid');
  assert.notEqual(r.b, 'mid');
  assert.ok(POSITIONS.includes(r.b));
});
