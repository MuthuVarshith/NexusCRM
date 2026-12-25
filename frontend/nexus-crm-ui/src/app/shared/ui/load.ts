import { computed, Signal } from '@angular/core';
import { rxResource, RxResourceOptions } from '@angular/core/rxjs-interop';

export interface Loaded<T, V = T | undefined> {
  /** The latest answer; undefined while there is none, also after a failure. */
  readonly value: Signal<V>;
  readonly error: Signal<Error | undefined>;
  readonly isLoading: Signal<boolean>;
  hasValue(): this is Loaded<T, T>;
  reload(): boolean;
  /** Shows a newer version, usually the answer to a change. */
  set(value: T): void;
}

/**
 * `rxResource` whose `value()` does not throw after a failed request. Templates read `value()` inside `<app-resource>`,
 * and Angular evaluates that content even while the error message is shown instead of it.
 */
export function load<T, P>(options: RxResourceOptions<T, P>): Loaded<T> {
  const resource = rxResource(options);
  return {
    value: computed(() => (resource.hasValue() ? resource.value() : undefined)),
    error: resource.error,
    isLoading: resource.isLoading,
    hasValue: () => resource.hasValue(),
    reload: () => resource.reload(),
    set: (value) => resource.set(value),
  } as Loaded<T>;
}
