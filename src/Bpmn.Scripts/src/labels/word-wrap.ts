import type { FontMetricsProvider, LabelFontStyle } from './font-metrics.js';

/**
 * Deterministic word wrapping (specification section 4.5).
 *
 * Rules, in priority order:
 *  1. Explicit newlines are mandatory breaks and are never collapsed.
 *  2. Lines break only between words: after whitespace, or at a Unicode word boundary in
 *     scripts written without spaces (CJK, Thai, ...). A hyphenated or punctuated word such
 *     as "risk-category" is one word.
 *  3. A word is never split. A single word wider than the line takes a line of its own
 *     and overflows it.
 *  4. Text is never truncated. Clipping a fixed label box is a presentation choice made
 *     later; the full string always survives here.
 */

const wordSegmenter = createSegmenter();

/** Scripts written without spaces, where a word boundary is itself a break opportunity. */
const unspacedScript = /[\p{Script=Han}\p{Script=Hiragana}\p{Script=Katakana}\p{Script=Thai}\p{Script=Lao}\p{Script=Khmer}\p{Script=Myanmar}\p{Script=Tibetan}]/u;

export function wrapText(
  text: string,
  maxWidth: number,
  style: LabelFontStyle,
  metrics: FontMetricsProvider,
): readonly string[] {
  if (text === '') return [''];

  const lines: string[] = [];
  for (const paragraph of text.split('\n')) {
    if (paragraph === '') {
      lines.push('');
      continue;
    }
    lines.push(...wrapParagraph(paragraph, maxWidth, style, metrics));
  }
  return lines;
}

function wrapParagraph(
  paragraph: string,
  maxWidth: number,
  style: LabelFontStyle,
  metrics: FontMetricsProvider,
): readonly string[] {
  // A non-positive box cannot wrap meaningfully; emit one line rather than loop forever.
  if (maxWidth <= 0) return [paragraph];

  const lines: string[] = [];
  let current = '';

  for (const chunk of segmentWords(paragraph)) {
    const candidate = current + chunk;
    if (metrics.measure(candidate.trimEnd(), style) <= maxWidth) {
      current = candidate;
      continue;
    }

    // The word does not fit after existing content: break the line first. A word wider
    // than the line on its own stays whole and overflows rather than being split.
    if (current.trimEnd() !== '') {
      lines.push(current.trimEnd());
      current = chunk.trimStart();
    } else {
      current = chunk;
    }
  }

  if (current.trimEnd() !== '' || lines.length === 0) lines.push(current.trimEnd());
  return lines;
}

/**
 * Splits into word-plus-trailing-whitespace chunks, so a break always happens between words
 * and the space that justified it is dropped from the end of the line. Word-segmenter pieces
 * of one word (such as "risk", "-", "category") are rejoined unless they meet in an unspaced
 * script.
 */
function segmentWords(text: string): readonly string[] {
  if (wordSegmenter !== null) {
    const chunks: string[] = [];
    for (const { segment } of wordSegmenter.segment(text)) {
      const last = chunks.at(-1);
      // Whitespace belongs to the word it follows: that keeps "word " as one unit and
      // lets trimEnd drop it exactly when the line breaks there.
      if (last !== undefined && (/^\s+$/u.test(segment) || joinsWord(last, segment))) {
        chunks[chunks.length - 1] = last + segment;
      } else {
        chunks.push(segment);
      }
    }
    return chunks;
  }

  return text.split(/(?<=\s)/u);
}

function joinsWord(previous: string, segment: string): boolean {
  if (/\s$/u.test(previous)) return false;
  return !unspacedScript.test(previous.at(-1) ?? '') && !unspacedScript.test(segment.charAt(0));
}

function createSegmenter(): Intl.Segmenter | null {
  if (typeof Intl === 'undefined' || typeof Intl.Segmenter !== 'function') return null;
  return new Intl.Segmenter(undefined, { granularity: 'word' });
}
