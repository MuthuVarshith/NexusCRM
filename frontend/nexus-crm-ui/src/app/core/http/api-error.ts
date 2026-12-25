import { HttpErrorResponse } from '@angular/common/http';
import { FormGroup } from '@angular/forms';

/** What the API said went wrong, in a form that screens can show. */
export class ApiError {
  constructor(
    readonly status: number,
    readonly message: string,
    readonly code: string | null = null,
    readonly fields: Record<string, string[]> = {},
    readonly details: unknown = null,
    readonly reference: string | null = null,
  ) {}

  static from(error: unknown): ApiError {
    if (error instanceof ApiError) return error;
    if (!(error instanceof HttpErrorResponse)) return new ApiError(0, 'Something unexpected happened. Reload the page.');
    if (error.status === 0) return new ApiError(0, 'NexusCRM cannot be reached. Check your connection and try again.');
    if (error.status === 429) return new ApiError(429, 'Too many attempts. Wait a minute and try again.');
    const body = error.error ?? {};
    return new ApiError(
      error.status,
      typeof body.title === 'string' ? body.title : 'The request failed. Try again in a moment.',
      body.code ?? null,
      body.errors ?? {},
      body.details ?? null,
      body.correlationId ?? null,
    );
  }
}

/**
 * Puts the server's field messages on the matching controls.
 * Returns the message for the top of the form when something is left that no field can show.
 */
export function applyApiError(form: FormGroup, error: unknown): string | null {
  const problem = ApiError.from(error);
  const unmatched: string[] = [];
  for (const [field, messages] of Object.entries(problem.fields)) {
    const control = form.get(field);
    if (!control) {
      unmatched.push(...messages);
      continue;
    }
    control.setErrors({ server: messages[0] });
    control.markAsTouched();
  }
  if (unmatched.length) return unmatched.join(' ');
  return Object.keys(problem.fields).length ? null : problem.message;
}
