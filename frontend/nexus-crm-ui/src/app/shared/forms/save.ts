import { signal } from '@angular/core';
import { FormGroup } from '@angular/forms';
import { firstValueFrom, Observable } from 'rxjs';
import { ApiError, applyApiError } from '../../core/http/api-error';

/** The state of saving a form: busy, what went wrong, and running a request with both. */
export function createSaver(form: FormGroup) {
  const saving = signal(false);
  const error = signal<string | null>(null);
  return {
    saving: saving.asReadonly(),
    error: error.asReadonly(),
    fail: (message: string | null) => error.set(message),
    /** Resolves to the response, or to null after the form shows the error. Duplicates can be handled by the caller. */
    async run<T>(request: Observable<T>, onProblem?: (problem: ApiError) => boolean): Promise<{ value: T } | null> {
      form.markAllAsTouched();
      if (form.invalid || saving()) return null;
      saving.set(true);
      error.set(null);
      try {
        return { value: await firstValueFrom(request, { defaultValue: undefined as T }) };
      } catch (problem) {
        if (!onProblem?.(ApiError.from(problem))) error.set(applyApiError(form, problem));
        return null;
      } finally {
        saving.set(false);
      }
    },
  };
}
