import { DestroyRef, effect, inject, Signal, signal } from '@angular/core';
import { AbstractControl } from '@angular/forms';

const phone = /^\+?[0-9 ()./-]{5,40}$/;

/** The same shape the API accepts for phone numbers. */
export function phoneValidator(control: AbstractControl) {
  return !control.value || phone.test(control.value) ? null : { phone: true };
}

export function urlValidator(control: AbstractControl) {
  return !control.value || /^https?:\/\/[^\s]+\.[^\s]+$/.test(control.value) ? null : { url: true };
}

export function errorText(control: AbstractControl): string {
  const errors = control.errors;
  if (!errors) return '';
  if (errors['server']) return errors['server'];
  if (errors['required']) return 'This is needed.';
  if (errors['email']) return 'Enter an address like name@example.com.';
  if (errors['minlength']) return `Use at least ${errors['minlength'].requiredLength} characters.`;
  if (errors['maxlength']) return `Use at most ${errors['maxlength'].requiredLength} characters.`;
  if (errors['min']) return `Enter ${errors['min'].min} or more.`;
  if (errors['max']) return `Enter ${errors['max'].max} or less.`;
  if (errors['phone']) return 'Enter a phone number, for example +47 22 33 44 55.';
  if (errors['url']) return 'Start with https:// or http://.';
  return 'Check this value.';
}

/** The error of a control as a signal, so that it follows validation, touching and server answers. */
export function controlError(control: Signal<AbstractControl>): Signal<string> {
  const text = signal('');
  effect((onCleanup) => {
    const current = control();
    const update = () => text.set(errorText(current));
    update();
    const subscription = current.events.subscribe(update);
    onCleanup(() => subscription.unsubscribe());
  });
  return text.asReadonly();
}

/** Turns `''` into `null`, which is how the API spells "not given". */
export function orNull(value: string | null | undefined): string | null {
  const text = value?.trim();
  return text ? text : null;
}

/** Warns before the browser tab closes with unsaved changes. */
export function warnOnLeave(isDirty: () => boolean): void {
  const handler = (event: BeforeUnloadEvent) => {
    if (isDirty()) event.preventDefault();
  };
  addEventListener('beforeunload', handler);
  inject(DestroyRef).onDestroy(() => removeEventListener('beforeunload', handler));
}
