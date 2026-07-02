// server/tests/rank.test.js
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mmrToRank, computeDelta, masteryLevel } from '../src/matchmaking/RankCalculator.js';

test('MMR maps across the ladder', () => {
  assert.equal(mmrToRank(700).tier, 'Unranked');
  assert.equal(mmrToRank(950).tier, 'Strip');
  assert.equal(mmrToRank(1200).tier, 'Junction');
  assert.equal(mmrToRank(1500).tier, 'Channel');
  assert.equal(mmrToRank(1800).tier, 'Architecture');
  assert.equal(mmrToRank(2100).tier, 'Stage IV');
  assert.equal(mmrToRank(2400).tier, 'Cathedral');
});

test('Elo delta is symmetric for an even match', () => {
  const win = computeDelta(1500, 1500, true);
  const loss = computeDelta(1500, 1500, false);
  assert.ok(win > 0, 'winning even match gains MMR');
  assert.equal(win, -loss, 'even-match win and loss are equal and opposite');
});

test('Beating a stronger enemy gains more than beating a weaker one', () => {
  const vsStronger = computeDelta(1400, 1600, true);
  const vsWeaker = computeDelta(1600, 1400, true);
  assert.ok(vsStronger > vsWeaker);
});

test('Mastery level grows with points', () => {
  assert.equal(masteryLevel(0), 1);
  assert.ok(masteryLevel(2500) > masteryLevel(500));
});
