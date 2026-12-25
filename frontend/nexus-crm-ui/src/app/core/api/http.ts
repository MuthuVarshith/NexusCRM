import { HttpParams } from '@angular/common/http';

export const API = '/api/v1';

export type QueryValue = string | number | boolean | null | undefined | readonly string[];
export type Query = Record<string, QueryValue>;

/** Leaves out empty values and repeats the key for lists, as the API expects. */
export function toParams(query: Query): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(query)) {
    if (value === null || value === undefined || value === '') continue;
    for (const item of Array.isArray(value) ? value : [value]) params = params.append(key, String(item));
  }
  return params;
}

/** A plain link to a download; the session cookie authorizes it. */
export function exportUrl(path: string, query: Query): string {
  const params = toParams(query).toString();
  return `${API}/${path}${params ? `?${params}` : ''}`;
}
