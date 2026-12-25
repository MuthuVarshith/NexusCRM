import type { BoardCard, BoardColumn } from '../../core/api/models';
import { moveCard } from './move-card';

const card = (id: string, baseValue: number) => ({ id, baseValue }) as BoardCard;
const column = (id: string, probability: number, deals: BoardCard[]) => {
  const totalValue = deals.reduce((sum, deal) => sum + deal.baseValue, 0);
  return {
    stage: { id, probability },
    deals,
    dealCount: deals.length,
    totalValue,
    weightedValue: (totalValue * probability) / 100,
  } as BoardColumn;
};
const ids = (result: BoardColumn) => result.deals.map((deal) => deal.id);

describe('moveCard', () => {
  const [a, b, c] = [card('a', 100), card('b', 200), card('c', 400)];
  const board = [column('new', 10, [a, b]), column('talks', 50, [c])];

  it('moves a card between stages and keeps the totals right', () => {
    const { columns, afterDealId } = moveCard(board, a, 'new', 'talks', 1);
    expect(columns.map(ids)).toEqual([['b'], ['c', 'a']]);
    expect(afterDealId).toBe('c');
    expect(columns[0]).toMatchObject({ dealCount: 1, totalValue: 200, weightedValue: 20 });
    expect(columns[1]).toMatchObject({ dealCount: 2, totalValue: 500, weightedValue: 250 });
  });

  it('has nothing above a card dropped at the top', () => {
    expect(moveCard(board, a, 'new', 'talks', 0).afterDealId).toBeNull();
  });

  it('reorders inside a stage without changing totals', () => {
    const { columns, afterDealId } = moveCard(board, a, 'new', 'new', 1);
    expect(ids(columns[0])).toEqual(['b', 'a']);
    expect(afterDealId).toBe('b');
    expect(columns[0].totalValue).toBe(300);
  });

  it('leaves the original board alone, so a refused move can be undone', () => {
    moveCard(board, a, 'new', 'talks', 0);
    expect(board.map(ids)).toEqual([['a', 'b'], ['c']]);
  });
});
