import { defineConfig } from 'vitest/config';

export default defineConfig({
  server: {
    fs: { allow: ['.', '../../icons', '../../rules'] },
  },
  test: {
    // Pure functions and JointJS model operations run in Node; DOM suites opt in with
    // a `// @vitest-environment jsdom` docblock.
    environment: 'node',
    include: ['test/**/*.test.ts'],
    globals: false,
    // Pre-bundle @joint/core like the production build so its circular ESM imports resolve.
    deps: {
      optimizer: {
        ssr: {
          enabled: true,
          include: ['@joint/core'],
        },
      },
    },
  },
});
