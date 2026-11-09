import { createHash } from 'node:crypto';

import { round } from './svg-font.mjs';

export function iconGlyph({ iconId, upstreamName, isInnerSymbol = false, codePoint, pathData }, boxSize, fontMetrics) {
  return {
    iconId,
    upstreamName,
    isInnerSymbol,
    codePoint,
    pathData,
    viewBox: `0 0 ${boxSize} ${boxSize}`,
    baseline: round(fontMetrics.ascent * boxSize / fontMetrics.unitsPerEm),
    alignment: 'middle',
    accessibilityLabel: iconId.charAt(0).toUpperCase() + iconId.slice(1).replaceAll('-', ' '),
  };
}

export function serializeIconManifest({ comment, source, attribution, fontMetrics, icons, assignments }) {
  return `${JSON.stringify({
    $comment: comment,
    manifestVersion: '1.0.0',
    source: {
      repository: source.repository,
      package: source.package,
      version: source.version,
      sourceFile: source.sourceFile,
      sourceSha256: source.sourceSha256,
      license: source.license,
      licenseHolder: source.licenseHolder,
      attribution,
    },
    fontMetrics,
    icons,
    assignments,
    contentHash: createHash('sha256').update(JSON.stringify({ icons, assignments })).digest('hex'),
  }, null, 2)}\n`;
}
