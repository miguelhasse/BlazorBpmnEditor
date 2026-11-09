export function parseFontFace(svg) {
  const match = /<font-face\b([^>]*)\/?>/.exec(svg);
  if (match === null) throw new Error('No <font-face> element in the vendored font.');

  const attribute = (name) => {
    const found = new RegExp(`${name}="([^"]*)"`).exec(match[1]);
    return found === null ? null : Number(found[1]);
  };

  const unitsPerEm = attribute('units-per-em');
  const ascent = attribute('ascent');
  const descent = attribute('descent');
  if (!Number.isFinite(unitsPerEm) || unitsPerEm <= 0 || !Number.isFinite(ascent) || !Number.isFinite(descent)) {
    throw new Error('<font-face> has missing or invalid units-per-em, ascent or descent.');
  }
  return { unitsPerEm, ascent, descent };
}

export function parseGlyphs(svg) {
  const glyphs = new Map();
  for (const match of svg.matchAll(/<glyph\b([^>]*?)\/?>/g)) {
    const attributes = match[1];
    const name = /glyph-name="([^"]*)"/.exec(attributes)?.[1];
    const data = /\sd="([^"]*)"/.exec(attributes)?.[1];
    const unicode = /unicode="([^"]*)"/.exec(attributes)?.[1] ?? null;
    if (name === undefined || data === undefined) continue;
    if (glyphs.has(name)) throw new Error(`Duplicate glyph '${name}' in the vendored font.`);
    glyphs.set(name, { name, data, unicode });
  }
  return glyphs;
}

/** Rounds to a fixed precision and avoids emitting "-0". */
export function round(value) {
  const rounded = Number(value.toFixed(3));
  return Object.is(rounded, -0) ? 0 : rounded;
}

const numberPattern = /[-+]?(?:\d+(?:\.\d*)?|\.\d+)(?:e[-+]?\d+)?/gi;

function* pathSegments(data) {
  const tokens = data.match(new RegExp(`[A-Za-z]|${numberPattern.source}`, 'gi')) ?? [];
  if (tokens.join('') !== data.replace(/[\s,]/g, '') || !/^[Mm]$/.test(tokens[0])) {
    throw new Error(`Invalid SVG path: ${data.slice(0, 40)}`);
  }

  let index = 0;
  let command = '';
  while (index < tokens.length) {
    const token = tokens[index];
    if (/^[A-Za-z]$/.test(token)) {
      command = token;
      index += 1;
    } else {
      if (command.toUpperCase() === 'Z') throw new Error('Unexpected SVG path arguments after closepath.');
      if (command === 'M') command = 'L';
      if (command === 'm') command = 'l';
    }

    const upper = command.toUpperCase();
    const count = { M: 2, L: 2, H: 1, V: 1, C: 6, S: 4, Q: 4, T: 2, A: 7, Z: 0 }[upper];
    if (count === undefined) throw new Error(`Unsupported SVG path command '${command}'.`);
    const values = tokens.slice(index, index + count).map(Number);
    if (values.length !== count || !values.every(Number.isFinite)) {
      throw new Error(`Missing or invalid argument for SVG path command '${command}'.`);
    }
    if (upper === 'A' && (values[0] < 0 || values[1] < 0
      || ![0, 1].includes(values[3]) || ![0, 1].includes(values[4]))) {
      throw new Error(`Invalid SVG arc radii or flags for '${command}'.`);
    }
    index += count;
    yield { command, upper, values };
  }
}

/**
 * Bakes scale and Y reflection into path data. Absolute points use (x*s, (ascent-y)*s),
 * relative deltas use (dx*s, -dy*s), and reflection reverses arc rotation and sweep.
 */
export function transformPath(data, scale, ascent, { absolute = false } = {}) {
  const out = [];
  let x = 0;
  let y = ascent * scale;
  let startX = x;
  let startY = y;

  for (const { command, upper, values } of pathSegments(data)) {
    const relative = command !== upper;
    const toX = (value) => value * scale + (absolute && relative ? x : 0);
    const toY = (value) => relative ? -value * scale + (absolute ? y : 0) : (ascent - value) * scale;
    let points;
    switch (upper) {
      case 'M':
      case 'L':
      case 'T':
      case 'C':
      case 'S':
      case 'Q':
        points = values.map((value, index) => index % 2 === 0 ? toX(value) : toY(value));
        if (absolute) {
          [x, y] = points.slice(-2);
          if (upper === 'M') {
            startX = x;
            startY = y;
          }
        }
        break;
      case 'H':
        points = [toX(values[0])];
        if (absolute) [x] = points;
        break;
      case 'V':
        points = [toY(values[0])];
        if (absolute) [y] = points;
        break;
      case 'A': {
        const [rx, ry, rotation, largeArc, sweep, endX, endY] = values;
        points = [rx * scale, ry * scale, -rotation, largeArc, 1 - sweep, toX(endX), toY(endY)];
        if (absolute) [x, y] = points.slice(-2);
        break;
      }
      case 'Z':
        points = [];
        x = startX;
        y = startY;
        break;
    }
    out.push(absolute ? upper : command, ...points.map(round));
  }

  return out
    .map((value, position) => {
      const previous = out[position - 1];
      const needsSpace = position > 0 && typeof value === 'number' && typeof previous === 'number';
      return (needsSpace ? ' ' : '') + String(value);
    })
    .join('')
    .replace(/([A-Za-z])/g, ' $1')
    .trim();
}

export function verifyAbsolutePath(data, boxSize) {
  for (const { command, values } of pathSegments(data)) {
    if (!'MLHVCAZ'.includes(command)) throw new Error(`Unexpected absolute icon path command '${command}'.`);
    const coordinates = command === 'A' ? [values[0], values[1], values[5], values[6]] : values;
    if (coordinates.some((value) => value < 0 || value > boxSize)) {
      throw new Error(`Path coordinates must lie inside 0..${boxSize}.`);
    }
  }
}
