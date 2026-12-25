import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, FormGroup } from '@angular/forms';
import { ApiError, applyApiError } from './api-error';

const failure = (status: number, error: unknown) => new HttpErrorResponse({ status, error });

describe('API errors', () => {
  it('reads the problem details the API sends', () => {
    const problem = ApiError.from(failure(409, { title: 'Somebody changed this lead.', code: 'stale', correlationId: 'abc' }));
    expect(problem).toMatchObject({ status: 409, message: 'Somebody changed this lead.', code: 'stale', reference: 'abc' });
  });

  it.each([
    [0, 'cannot be reached'],
    [429, 'Too many attempts'],
    [502, 'request failed'],
  ])('explains status %i without technical detail', (status, text) => {
    expect(ApiError.from(failure(status, '<html>bad gateway</html>')).message).toContain(text);
  });

  it('puts field messages on their controls', () => {
    const form = new FormGroup({ email: new FormControl('taken@example.com') });
    expect(applyApiError(form, failure(400, { title: 'Invalid', errors: { email: ['Already in use.'] } }))).toBeNull();
    expect(form.controls.email.errors).toEqual({ server: 'Already in use.' });
    form.controls.email.setValue('new@example.com');
    expect(form.valid).toBe(true);
  });

  it('keeps messages that no control can show', () => {
    const form = new FormGroup({ email: new FormControl('') });
    expect(applyApiError(form, failure(400, { errors: { stageId: ['Choose a stage.'] } }))).toBe('Choose a stage.');
  });
});
