// server/src/matchmaking/RankCalculator.js
// MMR (Elo-style) updates + mapping MMR to NEON STRIKE's rank ladder:
//   Unranked → Strip I-III → Junction I-III → Channel I-III →
//   Architecture I-III → Stage IV → Cathedral
// (mirrors the UI/UX rank progression).

const K_FACTOR = 32;

/** Expected score for A vs B. */
function expected(a, b) {
  return 1 / (1 + 10 ** ((b - a) / 400));
}

/**
 * Compute new MMRs for a finished match.
 * @returns {{ delta:number }} delta to apply to each winner (+) / loser (-).
 */
export function computeDelta(teamAvgMmr, enemyAvgMmr, won) {
  const exp = expected(teamAvgMmr, enemyAvgMmr);
  const score = won ? 1 : 0;
  return Math.round(K_FACTOR * (score - exp));
}

// MMR thresholds → ladder. Each named tier spans 3 divisions except the apex.
const TIERS = [
  { name: 'Strip',        base: 0,    divisions: 3, span: 100 },   // 0-299
  { name: 'Junction',     base: 1100, divisions: 3, span: 100 },   // shifted by start MMR
  { name: 'Channel',      base: 1400, divisions: 3, span: 100 },
  { name: 'Architecture', base: 1700, divisions: 3, span: 100 },
  { name: 'Stage IV',     base: 2000, divisions: 1, span: 250 },
  { name: 'Cathedral',    base: 2250, divisions: 1, span: Infinity },
];

const ROMAN = ['', 'I', 'II', 'III'];

/** Map an MMR value to { tier, division, label }. */
export function mmrToRank(mmr) {
  if (mmr < 1100) {
    // Provisional / entry: Strip divisions scaled under 1100
    const div = Math.min(3, Math.max(1, Math.floor((mmr - 800) / 100) + 1));
    return mmr < 800
      ? { tier: 'Unranked', division: 0, label: 'Unranked' }
      : { tier: 'Strip', division: div, label: `Strip ${ROMAN[div]}` };
  }
  for (let i = TIERS.length - 1; i >= 0; i--) {
    const t = TIERS[i];
    if (mmr >= t.base) {
      if (t.divisions === 1) return { tier: t.name, division: 0, label: t.name };
      const div = Math.min(t.divisions, Math.floor((mmr - t.base) / t.span) + 1);
      return { tier: t.name, division: div, label: `${t.name} ${ROMAN[div]}` };
    }
  }
  return { tier: 'Unranked', division: 0, label: 'Unranked' };
}

export function masteryLevel(points) {
  // Smooth curve: lvl grows ~ sqrt of points.
  return Math.max(1, Math.floor(Math.sqrt(points / 100)) + 1);
}
