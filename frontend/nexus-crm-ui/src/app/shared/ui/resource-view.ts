import { Component, computed, input, output } from '@angular/core';
import { ApiError } from '../../core/http/api-error';
import { EmptyState, Skeleton } from './bits';

export interface Loadable {
  isLoading(): boolean;
  hasValue(): boolean;
  error(): Error | undefined;
  reload(): boolean;
}

/**
 * Shows the loading, error or finished state of a request. Content that is already on screen stays while it reloads,
 * so filtering a list does not make the page flicker.
 */
@Component({
  selector: 'app-resource',
  imports: [EmptyState, Skeleton],
  template: `
    @if (problem(); as problem) {
      <app-empty
        icon="circle-alert"
        [title]="problem.status === 404 ? 'Not found' : 'This could not be loaded'"
        [text]="problem.message"
        role="alert"
      >
        @if (problem.status !== 404 && problem.status !== 403) {
          <button type="button" class="btn" (click)="retry()">Try again</button>
        }
      </app-empty>
    } @else if (of().hasValue()) {
      <div [class.stale]="of().isLoading()" [attr.aria-busy]="of().isLoading()"><ng-content /></div>
    } @else {
      <app-skeleton [count]="rows()" />
    }
  `,
  styles: `
    :host {
      display: block;
    }
    .stale {
      opacity: 0.6;
      transition: opacity 150ms 150ms;
    }
  `,
})
export class ResourceView {
  readonly of = input.required<Loadable>();
  readonly rows = input(8);
  readonly retried = output<void>();
  protected readonly problem = computed(() => {
    const error = this.of().error();
    return error ? ApiError.from(error.cause ?? error) : null;
  });

  protected retry(): void {
    this.of().reload();
    this.retried.emit();
  }
}
