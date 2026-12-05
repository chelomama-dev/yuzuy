export interface ParsedCurlCommand {
  method: string;
  url: string;
  headers: Array<{ key: string; value: string }>;
  body: string;
}

const allowedMethods = new Set(['GET', 'POST', 'PUT', 'PATCH', 'DELETE', 'HEAD']);

function tokenizeShell(input: string): string[] {
  const normalized = input.replace(/\\\r?\n/g, ' ').trim();
  const tokens: string[] = [];
  let current = '';
  let quote: "'" | '"' | null = null;

  for (let i = 0; i < normalized.length; i++) {
    const ch = normalized[i];

    if (quote) {
      if (ch === '\\' && quote === '"' && i + 1 < normalized.length) {
        current += normalized[++i];
      } else if (ch === quote) {
        quote = null;
      } else {
        current += ch;
      }
      continue;
    }

    if (ch === "'" || ch === '"') {
      quote = ch;
    } else if (/\s/.test(ch)) {
      if (current.length > 0) {
        tokens.push(current);
        current = '';
      }
    } else if (ch === '\\' && i + 1 < normalized.length) {
      current += normalized[++i];
    } else {
      current += ch;
    }
  }

  if (current.length > 0) {
    tokens.push(current);
  }
  return tokens;
}

export function parseCurlCommand(raw: string): ParsedCurlCommand {
  const tokens = tokenizeShell(raw);
  if (tokens.length === 0) {
    throw new Error('Pega un comando cURL válido.');
  }

  let index = tokens[0].toLowerCase() === 'curl' ? 1 : 0;
  let method: string | null = null;
  let url = '';
  const headers: Array<{ key: string; value: string }> = [];
  const bodyParts: string[] = [];

  while (index < tokens.length) {
    const token = tokens[index];

    if ((token === '-X' || token === '--request') && index + 1 < tokens.length) {
      method = tokens[++index].toUpperCase();
    } else if ((token === '-H' || token === '--header') && index + 1 < tokens.length) {
      const header = tokens[++index];
      const colonIdx = header.indexOf(':');
      if (colonIdx > 0) {
        headers.push({
          key: header.slice(0, colonIdx).trim(),
          value: header.slice(colonIdx + 1).trim(),
        });
      }
    } else if (
      (token === '-d' ||
        token === '--data' ||
        token === '--data-raw' ||
        token === '--data-binary' ||
        token === '--data-urlencode') &&
      index + 1 < tokens.length
    ) {
      bodyParts.push(tokens[++index]);
    } else if (token === '--url' && index + 1 < tokens.length) {
      url = tokens[++index];
    } else if (token === '-I' || token === '--head') {
      method = 'HEAD';
    } else if (!token.startsWith('-') && !url && /^https?:\/\//i.test(token)) {
      url = token;
    }

    index++;
  }

  if (!url) {
    throw new Error('No se encontró ninguna URL http:// o https:// en el comando cURL.');
  }

  const resolvedMethod = method ?? (bodyParts.length > 0 ? 'POST' : 'GET');
  if (!allowedMethods.has(resolvedMethod)) {
    throw new Error(`Método HTTP no soportado: ${resolvedMethod}`);
  }

  return {
    method: resolvedMethod,
    url,
    headers,
    body: bodyParts.join('&'),
  };
}
