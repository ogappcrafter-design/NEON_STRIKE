// server/tests/reconnect.test.js
// Mobile reconnection: a dropped player must keep their slot, be able to rejoin,
// and must never deadlock the champion-select ready gate.
import test from 'node:test';
import assert from 'node:assert/strict';
import { GameSession } from '../src/game/GameSession.js';

function makeSession() {
  return new GameSession({
    id: 'sess-rc',
    queue: 'ranked',
    phase: 'champion_select',
    teams: {
      0: { players: [{ playerId: 'a1', mmr: 1200 }, { playerId: 'a2', mmr: 1250 }], roles: {}, avgMmr: 1225 },
      1: { players: [{ playerId: 'b1', mmr: 1210 }, { playerId: 'b2', mmr: 1240 }], roles: {}, avgMmr: 1225 },
    },
  });
}

test('a dropped player keeps their slot and hero pick', () => {
  const s = makeSession();
  s.pickHero('a1', 'Void');
  assert.equal(s.markDisconnected('a1'), true);
  assert.equal(s.isDisconnected('a1'), true);
  // Slot preserved.
  assert.ok(s.allPlayerIds().includes('a1'));
  assert.equal(s.picks.a1, 'Void');
});

test('rejoin restores team, phase, and hero', () => {
  const s = makeSession();
  s.pickHero('b2', 'Lumen');
  s.markDisconnected('b2');

  const payload = s.rejoin('b2');
  assert.ok(payload);
  assert.equal(payload.sessionId, 'sess-rc');
  assert.equal(payload.team, 1);
  assert.equal(payload.hero, 'Lumen');
  assert.equal(payload.phase, 'champion_select');
  assert.equal(s.isDisconnected('b2'), false);
});

test('a stranger cannot rejoin or be marked disconnected', () => {
  const s = makeSession();
  assert.equal(s.markDisconnected('intruder'), false);
  assert.equal(s.rejoin('intruder'), null);
});

test('a disconnected player does not deadlock the ready gate', () => {
  const s = makeSession();
  s.markDisconnected('b2');            // dropped during champion select
  s.markReady('a1');
  s.markReady('a2');
  assert.equal(s.markReady('b1'), 'in_game');  // starts without the dropped player
  assert.equal(s.phase, 'in_game');
});

test('a connected player still blocks the ready gate', () => {
  const s = makeSession();
  s.markReady('a1');
  s.markReady('a2');
  assert.equal(s.markReady('b1'), 'champion_select'); // b2 present but not ready
});

test('awaySeconds reports 0 for connected players and counts for dropped ones', () => {
  const s = makeSession();
  assert.equal(s.awaySeconds('a1'), 0);
  s.markDisconnected('a1');
  assert.ok(s.awaySeconds('a1') >= 0);
  s.rejoin('a1');
  assert.equal(s.awaySeconds('a1'), 0);
});
