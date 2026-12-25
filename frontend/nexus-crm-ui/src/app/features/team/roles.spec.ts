import { readFileSync } from 'node:fs';
import { PERMISSION_GROUPS } from './roles';

describe('role editor', () => {
  it('offers every permission the API knows, exactly once', () => {
    const schema = readFileSync('src/app/core/api/schema.ts', 'utf8');
    const known = /^\s+Permission: (.+);$/m
      .exec(schema)![1]
      .split(' | ')
      .map((name) => JSON.parse(name) as string);
    const offered = PERMISSION_GROUPS.flatMap((group) => Object.keys(group.permissions));
    expect([...offered].sort()).toEqual([...known].sort());
  });
});
