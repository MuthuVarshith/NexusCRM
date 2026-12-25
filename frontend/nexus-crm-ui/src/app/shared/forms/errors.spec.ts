import { FormControl, Validators } from '@angular/forms';
import { errorText, orNull, phoneValidator, urlValidator } from './errors';

describe('form validation', () => {
  it.each(['+47 22 33 44 55', '(555) 010-2000', ''])('accepts the phone number "%s"', (value) =>
    expect(new FormControl(value, phoneValidator).valid).toBe(true),
  );

  it.each(['call me', '12', '+1 555 0100 ext 4'])('refuses the phone number "%s"', (value) =>
    expect(errorText(new FormControl(value, phoneValidator))).toContain('Enter a phone number'),
  );

  it('needs a scheme on web addresses, and only a web one', () => {
    expect(new FormControl('https://example.com', urlValidator).valid).toBe(true);
    expect(new FormControl('example.com', urlValidator).valid).toBe(false);
    expect(new FormControl('javascript:alert(1)', urlValidator).valid).toBe(false);
  });

  it('says how long a value may be', () => {
    expect(errorText(new FormControl('abc', Validators.maxLength(2)))).toBe('Use at most 2 characters.');
    expect(errorText(new FormControl(101, Validators.max(100)))).toBe('Enter 100 or less.');
  });

  it('sends blank text as nothing', () => {
    expect(orNull('  ')).toBeNull();
    expect(orNull(' x ')).toBe('x');
  });
});
