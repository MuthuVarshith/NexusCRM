import type { BoardCard, BoardColumn } from '../../core/api/models';

/** The board after moving a card, with totals that already fit, and the deal it now sits below (null at the top). */
export function moveCard(
  columns: readonly BoardColumn[],
  card: BoardCard,
  fromStageId: string,
  toStageId: string,
  index: number,
): { columns: BoardColumn[]; afterDealId: string | null } {
  let afterDealId: string | null = null;
  const moved = columns.map((column) => {
    let deals = column.deals;
    if (column.stage.id === fromStageId) deals = deals.filter((deal) => deal.id !== card.id);
    if (column.stage.id === toStageId) {
      deals = [...deals.slice(0, index), card, ...deals.slice(index)];
      afterDealId = deals[deals.indexOf(card) - 1]?.id ?? null;
    }
    if (deals === column.deals) return column;

    const added = Number(column.stage.id === toStageId) - Number(column.stage.id === fromStageId);
    const totalValue = column.totalValue + added * card.baseValue;
    return {
      ...column,
      deals,
      dealCount: column.dealCount + added,
      totalValue,
      weightedValue: (totalValue * column.stage.probability) / 100,
    };
  });
  return { columns: moved, afterDealId };
}
