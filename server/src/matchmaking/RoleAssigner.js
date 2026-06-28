// server/src/matchmaking/RoleAssigner.js
// Assigns the five THE STRIP positions to a team of players based on their
// declared role preferences, maximizing satisfied primary picks.
//
// Positions: mid, side-top, side-bot, jungle, roam (support/vision).

export const POSITIONS = ['mid', 'side_top', 'side_bot', 'jungle', 'roam'];

/**
 * @param {Array<{playerId:string, prefs:string[]}>} players  prefs ordered by preference
 * @returns {Record<string,string>} playerId -> position
 */
export function assignRoles(players) {
  const assignment = {};
  const taken = new Set();

  // Greedy by preference depth: try everyone's 1st pick, then 2nd, etc.
  const maxPref = Math.max(1, ...players.map((p) => (p.prefs?.length || 1)));
  for (let depth = 0; depth < maxPref; depth++) {
    for (const p of players) {
      if (assignment[p.playerId]) continue;
      const want = p.prefs?.[depth];
      if (want && POSITIONS.includes(want) && !taken.has(want)) {
        assignment[p.playerId] = want;
        taken.add(want);
      }
    }
  }

  // Fill any unassigned players into remaining open positions.
  const open = POSITIONS.filter((pos) => !taken.has(pos));
  for (const p of players) {
    if (assignment[p.playerId]) continue;
    assignment[p.playerId] = open.shift() || 'roam';
  }
  return assignment;
}
