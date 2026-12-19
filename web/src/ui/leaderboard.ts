import { KILL_POINTS, Standing, WIN_POINTS } from '../core/scoring';
import './leaderboard.css';

export function leaderboard(rows: Standing[], viewer?: number, className?: (id: number) => string): HTMLTableElement {
  const table = document.createElement('table');
  table.className = 'leaderboard';
  table.setAttribute('aria-label', 'Match leaderboard');
  const header = table.createTHead().insertRow();
  for (const label of ['#', 'Fighter', 'Wins', 'Kills', 'Outlasted', 'Round', 'Total']) {
    const th = document.createElement('th');
    th.textContent = label;
    header.appendChild(th);
  }
  const body = table.createTBody();
  for (const entry of rows) {
    const row = body.insertRow();
    row.classList.toggle('leader', entry.rank === 1);
    row.classList.toggle('me', entry.slotIndex === viewer);
    row.insertCell().textContent = String(entry.rank);
    const name = row.insertCell();
    const tag = document.createElement('span');
    tag.className = 'standing-slot';
    const team = entry.teamIndex === 0 ? 'Sun ' : entry.teamIndex === 1 ? 'Moon ' : '';
    tag.textContent = team + 'P' + (entry.slotIndex + 1);
    name.append(tag, entry.name);
    if (className) {
      const fighter = document.createElement('small');
      fighter.textContent = className(entry.classId);
      name.appendChild(fighter);
    }
    for (const stat of [entry.wins, entry.kills, entry.outlasted, '+' + entry.gained, entry.points]) {
      row.insertCell().textContent = String(stat);
    }
  }
  return table;
}

export const scoringKey = `+${WIN_POINTS} per win   ·   +${KILL_POINTS} per kill   ·   +1 per opponent outlasted`;
