export const WIN_POINTS = 100;
export const KILL_POINTS = 10;

export interface Standing {
  slotIndex: number;
  name: string;
  classId: number;
  teamIndex: number;
  wonRound: boolean;
  wins: number;
  kills: number;
  outlasted: number;
  points: number;
  gained: number;
  rank: number;
}

export function totalPoints(wins: number, kills: number, outlasted: number): number {
  return wins * WIN_POINTS + kills * KILL_POINTS + outlasted;
}

export function rankStandings(rows: Omit<Standing, 'rank'>[]): Standing[] {
  rows.sort((a, b) => b.points - a.points || a.slotIndex - b.slotIndex);
  let rank = 0;
  return rows.map((row, i) => {
    if (!i || row.points !== rows[i - 1].points) rank = i + 1;
    return { ...row, rank };
  });
}
