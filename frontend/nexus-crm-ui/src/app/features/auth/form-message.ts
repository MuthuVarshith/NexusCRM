import { Component, input } from '@angular/core';
import { Icon } from '../../shared/ui/icon';

@Component({
  selector: 'app-form-message',
  imports: [Icon],
  template: `
    @if (text(); as text) {
      <p class="form-error" role="alert"><app-icon name="circle-alert" [size]="17" /> {{ text }}</p>
    }
  `,
})
export class FormMessage {
  readonly text = input<string | null>(null);
}
