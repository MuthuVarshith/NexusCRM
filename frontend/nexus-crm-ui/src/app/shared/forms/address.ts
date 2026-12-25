import { NonNullableFormBuilder, Validators } from '@angular/forms';
import type { Address } from '../../core/api/models';
import { orNull } from './errors';

export function addressGroup(builder: NonNullableFormBuilder, address?: Address) {
  return builder.group({
    street: [address?.street ?? '', Validators.maxLength(200)],
    city: [address?.city ?? '', Validators.maxLength(100)],
    state: [address?.state ?? '', Validators.maxLength(100)],
    postalCode: [address?.postalCode ?? '', Validators.maxLength(20)],
    country: [address?.country ?? '', Validators.maxLength(100)],
  });
}

export function addressValue(value: Record<keyof Address, string>): Address {
  return {
    street: orNull(value.street),
    city: orNull(value.city),
    state: orNull(value.state),
    postalCode: orNull(value.postalCode),
    country: orNull(value.country),
  };
}

export function addressText(address: Address): string {
  const town = [address.postalCode, address.city].filter(Boolean).join(' ');
  return [address.street, town, address.state, address.country].filter(Boolean).join(', ');
}
