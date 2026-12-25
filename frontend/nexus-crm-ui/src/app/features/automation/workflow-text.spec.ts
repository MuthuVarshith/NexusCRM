import type { WorkflowAction } from '../../core/api/models';
import { describeAction, describeConditions } from './workflow-text';

describe('workflow sentences', () => {
  it('reads conditions as one sentence', () => {
    expect(
      describeConditions({
        conditions: [
          { field: 'Source', operator: 'Equals', value: 'EmailCampaign' },
          { field: 'Email', operator: 'IsEmpty', value: null },
        ],
      }),
    ).toBe('source is Email campaign and email is empty');
    expect(describeConditions({ conditions: [] })).toBeNull();
  });

  it('names the person, also after they left', () => {
    const action = { type: 'Notify', recipient: 'SpecificUser', userId: '1', message: 'Hi' } as WorkflowAction;
    expect(describeAction(action, [{ id: '1', name: 'Priya' }] as never)).toBe('Notify Priya: “Hi”');
    expect(describeAction(action, [])).toBe('Notify a former member: “Hi”');
  });
});
