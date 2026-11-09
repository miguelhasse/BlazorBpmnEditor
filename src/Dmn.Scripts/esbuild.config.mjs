import * as esbuild from 'esbuild';
import { mkdir, readdir, rename, rm, writeFile } from 'node:fs/promises';
import path from 'node:path';

const bundleName = 'Hasseware.AspNetCore.Components.Dmn.lib.module.js';
const manifestName = 'bundle-manifest.json';
const entryPoint = path.resolve('src/index.ts');
const outputDirectory = path.resolve('dist');
const release = process.argv.includes('--build-mode=Release');

// Every build writes into its own staging folder beside obj\ (same volume as dist\), so a concurrent
// build or a running app never observes a half-written bundle: files reach dist\ only by rename.
const stagingDirectory = path.resolve('obj', `esbuild-staging-${process.pid}-${Date.now()}`);
await mkdir(stagingDirectory, { recursive: true });

try {
  const result = await esbuild.build({
    entryPoints: [entryPoint],
    bundle: true,
    nodePaths: [path.resolve('node_modules')],
    minify: release,
    sourcemap: !release,
    metafile: true,
    logLevel: 'info',
    target: 'es2022',
    format: 'esm',
    outfile: path.join(stagingDirectory, bundleName),
    legalComments: 'eof',
    plugins: [{
      name: 'jointjs-oss-only',
      setup(build) {
        build.onResolve({ filter: /^@joint\/(plus|rappid)(\/|$)/ }, (args) => ({
          errors: [{ text: `Only JointJS OSS is allowed: ${args.path}` }],
        }));
      },
    }],
  });

  const output = Object.entries(result.metafile.outputs).find(([name]) => name.endsWith('.lib.module.js'));
  const requiredExports = ['afterStarted', 'afterWebStarted', 'mountDmnJointDiagram', 'updateDmnJointDiagram',
    'disposeDmnJointDiagram', 'focusDmnJointDiagram', 'setDmnHistoryShortcutScope', 'showDmnCanvasConfirmation',
    'executeDmnViewportCommand', 'executeDmnAppendAction'];
  if (output === undefined || output[1].bytes < 50000
    || requiredExports.some((name) => !output[1].exports.includes(name))) {
    throw new Error('The DMN canvas bundle is missing required exports or JointJS implementation.');
  }
  await writeFile(path.join(stagingDirectory, manifestName), JSON.stringify({
    buildMode: release ? 'Release' : 'Debug',
    bytes: output[1].bytes,
    exports: output[1].exports,
    inputs: Object.keys(result.metafile.inputs),
  }, null, 2));

  await publish(stagingDirectory, outputDirectory);
} finally {
  await rm(stagingDirectory, { recursive: true, force: true });
}

/**
 * Moves the staged files into dist\. Each rename replaces its target atomically; the manifest goes
 * last so its presence (and the MSBuild up-to-date check keyed on it) implies a complete bundle.
 * Files the new build no longer produces (the Debug source map after a Release build) are removed.
 */
async function publish(from, to) {
  await mkdir(to, { recursive: true });
  const staged = await readdir(from);
  const ordered = [...staged.filter((name) => name !== manifestName), manifestName];
  for (const name of ordered) {
    await renameWithRetry(path.join(from, name), path.join(to, name));
  }
  for (const name of await readdir(to)) {
    if (!staged.includes(name)) {
      await rm(path.join(to, name), { recursive: true, force: true });
    }
  }
}

async function renameWithRetry(source, target) {
  for (let attempt = 0; ; attempt++) {
    try {
      await rename(source, target);
      return;
    } catch (error) {
      // Windows refuses to replace a file another process has open for a moment (a parallel
      // build's rename, an antivirus scan, the dev server reading it); back off and retry.
      if (attempt >= 20 || !['EPERM', 'EBUSY', 'EACCES'].includes(error.code)) throw error;
      await new Promise((resolve) => setTimeout(resolve, 50 * (attempt + 1)));
    }
  }
}
