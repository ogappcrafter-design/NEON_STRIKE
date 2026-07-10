// server/tests/session.test.js
// GameSession lobby / champion-select state machine (pure, no DB access).
import test from 'node:test';
import assert from 'node:assert/strict';
import { GameSession } from '../src/game/GameSession.js';

function makeDescriptor() {
  return {
    id: 'sess-1',
    queue: 'ranked',
    phase: 'champion_select',
    teams: {
      0: { players: [{ playerId: 'a1', mmr: 1200 }, { playerId: 'a2', mmr: 1250 }], roles: {}, avgMmr: 1225 },
      1: { players: [{ playerId: 'b1', mmr: 1210 }, { playerId: 'b2', mmr: 1240 }], roles: {}, avgMmr: 1225 },
    },
  };
}

test('allPlayerIds lists every player across both teams', () => {
  const s = new GameSession(makeDescriptor());
  assert.deepEqual(s.allPlayerIds().sort(), ['a1', 'a2', 'b1', 'b2']);
});

test('teamOf resolves the correct side', () => {
  const s = new GameSession(makeDescriptor());
  assert.equal(s.teamOf('a1'), 0);
  assert.equal(s.teamOf('a2'), 0);
  assert.equal(s.teamOf('b1'), 1);
  assert.equal(s.teamOf('b2'), 1);
});

test('a hero cannot be mirror-picked within the same team', () => {
  const s = new GameSession(makeDescriptor());
  assert.equal(s.pickHero('a1', 'Lumen'), true);
  assert.equal(s.pickHero('a2', 'Lumen'), false); // same team, already taken
  assert.equal(s.picks.a2, undefined);
});

test('opposing teams may pick the same hero (blind-style)', () => {
  const s = new GameSession(makeDescriptor());
  assert.equal(s.pickHero('a1', 'Void'), true);
  assert.equal(s.pickHero('b1', 'Void'), true); // different team — allowed
  assert.equal(s.picks.a1, 'Void');
  assert.equal(s.picks.b1, 'Void');
});

test('picks are rejected outside champion_select', () => {
  const s = new GameSession(makeDescriptor());
  s.phase = 'in_game';
  assert.equal(s.pickHero('a1', 'Prism'), false);
});

test('phase flips to in_game only once every player is ready', () => {
  const s = new GameSession(makeDescriptor());
  assert.equal(s.markReady('a1'), 'champion_select');
  assert.equal(s.markReady('a2'), 'champion_select');
  assert.equal(s.markReady('b1'), 'champion_select');
  assert.equal(s.markReady('b2'), 'in_game'); // last one flips it
  assert.equal(s.phase, 'in_game');
});

test('marking the same player ready twice does not early-start', () => {
  const s = new GameSession(makeDescriptor());
  s.markReady('a1');
  s.markReady('a1');
  s.markReady('a1');
  assert.equal(s.phase, 'champion_select');
  assert.equal(s.ready.size, 1);
});
