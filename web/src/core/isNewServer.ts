function originOf(url: string): string | null {
  try {
    return new URL(url.trim()).origin;
  } catch {
    return null;
  }
}

/**
 * Whether the scheme, host or port changes: the API then deletes the stored headers and body (docs/api.md).
 * False while `url` is incomplete.
 */
export function isNewServer(savedUrl: string, url: string): boolean {
  const next = originOf(url);
  return next !== null && next !== originOf(savedUrl);
}
