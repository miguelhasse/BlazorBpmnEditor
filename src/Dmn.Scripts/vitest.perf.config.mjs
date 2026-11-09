import { defineConfig } from 'vitest/config';

import base from './vitest.config.mjs';

// Timing harness for the canvas hot paths; reports numbers, kept out of `npm test`.
export default defineConfig({
  ...base,
  test: {
    ...base.test,
    include: ['test/perf/**/*.perf.ts'],
    testTimeout: 120_000,
  },
});
