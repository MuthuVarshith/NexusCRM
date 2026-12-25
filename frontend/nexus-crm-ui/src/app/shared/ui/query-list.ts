import { computed, inject, Signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { Observable } from 'rxjs';
import type { Query, QueryValue } from '../../core/api/http';
import type { Paged } from '../../core/api/models';

/**
 * A list whose search, filters, sorting and page live in the address bar, so views can be bookmarked and shared,
 * and the back button undoes a filter.
 */
export function injectQueryList<T>(load: (query: Query) => Observable<Paged<T>>, defaults: Query = {}) {
  const route = inject(ActivatedRoute);
  const router = inject(Router);
  const params = toSignal(route.queryParamMap, { requireSync: true });

  const query: Signal<Query> = computed(() => {
    const map = params();
    const result: Query = { ...defaults };
    for (const key of map.keys) result[key] = map.getAll(key).length > 1 ? map.getAll(key) : map.get(key);
    return result;
  });
  const resource = rxResource({ params: query, stream: ({ params }) => load(params) });

  return {
    resource,
    query,
    items: computed(() => (resource.hasValue() ? resource.value().items : [])),
    page: computed(() => (resource.hasValue() ? resource.value() : null)),
    /** True when the user narrowed the list, which makes an empty result mean something else. */
    isFiltered: computed(() => params().keys.some((key) => key !== 'page' && key !== 'sort')),
    text: (key: string) => {
      const value = query()[key];
      return typeof value === 'string' ? value : null;
    },
    /** Changes some filters. Everything except paging starts at the first page again. */
    patch: (changes: Record<string, QueryValue>) =>
      void router.navigate([], {
        relativeTo: route,
        queryParams: { ...('page' in changes ? {} : { page: null }), ...blankToNull(changes) },
        queryParamsHandling: 'merge',
      }),
    clear: () => void router.navigate([], { relativeTo: route, queryParams: {} }),
    reload: () => resource.reload(),
  };
}

export type QueryList<T> = ReturnType<typeof injectQueryList<T>>;

function blankToNull(changes: Record<string, QueryValue>): Record<string, QueryValue> {
  return Object.fromEntries(Object.entries(changes).map(([key, value]) => [key, value === '' ? null : value]));
}
