import { inject, Injectable } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ApiError } from '../http/api-error';

@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly bar = inject(MatSnackBar);

  done(message: string): void {
    this.bar.open(message, undefined, { duration: 3500 });
  }

  /** Errors stay until dismissed, so nobody misses that their change was not saved. */
  failed(error: unknown): void {
    const problem = ApiError.from(error);
    const reference = problem.status >= 500 && problem.reference ? ` Reference: ${problem.reference.slice(0, 8)}` : '';
    this.bar.open(problem.message + reference, 'Dismiss', { politeness: 'assertive' });
  }
}
