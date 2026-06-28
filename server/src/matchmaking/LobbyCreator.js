// server/src/matchmaking/LobbyCreator.js
// Turns 2*TEAM_SIZE matched players into a balanced lobby: splits into two
// teams minimizing MMR gap, assigns roles per team, and writes a session record.
import { v4 as uuid } from 'uuid';
import { assignRoles } from './RoleAssigner.js';
import { config } from '../config.js';
import { redis, K } from '../cache/redis.js';

/**
 * @param {Array<{playerId, mmr, prefs}>} players  length === 2 * teamSize
 * @returns {object} session descriptor
 */
export function createLobby(players) {
  const sorted = [...players].sort((a, b) => b.mmr - a.mmr);

  // Snake draft into two teams for a tight MMR balance.
  const teamA = [], teamB = [];
  let sumA = 0, sumB = 0;
  for (const p of sorted) {
    if (sumA <= sumB) { teamA.push(p); sumA += p.mmr; }
    else { teamB.push(p); sumB += p.mmr; }
  }

  const sessionId = uuid();
  const session = {
    id: sessionId,
    createdAt: Date.now(),
    queue: 'ranked',
    teams: {
      // team 0 = Architecture, team 1 = Strip
      0: { players: teamA, roles: assignRoles(teamA), avgMmr: avg(teamA) },
      1: { players: teamB, roles: assignRoles(teamB), avgMmr: avg(teamB) },
    },
    phase: 'champion_select',
  };

  // Persist the live session in Redis for the game-server host to pick up.
  redis.set(K.session(sessionId), JSON.stringify(session), 'EX', 60 * 60);
  return session;
}

function avg(team) {
  if (!team.length) return config.mmrStart;
  return Math.round(team.reduce((s, p) => s + p.mmr, 0) / team.length);
}
