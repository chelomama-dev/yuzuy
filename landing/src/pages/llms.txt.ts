import type { APIRoute } from 'astro';
import { appUrl, cliInstall, cliUrl, githubUrl, home, playStoreUrl } from '../i18n/home';
import { guideIds, guides } from '../i18n/guides';
import { localizedPath, type Lang } from '../i18n/ui';

/** A plain summary for AI assistants (llmstxt.org), built from the home page's copy so both say the same. */
export const GET: APIRoute = ({ site }) => {
  const url = (lang: Lang, path: string | Record<Lang, string>) =>
    new URL(localizedPath(lang, path), site ?? 'https://getyuzuy.com').toString();
  const list = (items: string[]) => items.map((item) => `- ${item}`).join('\n');
  const links = (lang: Lang) =>
    list(guideIds.map((id) => `[${guides[id].title[lang]}](${url(lang, guides[id].paths)}): ${guides[id].summary[lang]}`));
  const { summary, plan, faq } = home.en;

  const text = `# Yuzuy

> ${summary}

## What the free plan includes

${list(plan.includes)}

## What it does not do yet

${list(plan.missing)}

## Command line

Install on Linux or macOS:

\`\`\`bash
${cliInstall}
\`\`\`

Every command accepts \`--json\`. \`yuzuy skill\` prints a skill that teaches an AI agent to use the CLI.

## Questions and answers

${faq.map((f) => `### ${f.question}\n\n${f.answer}`).join('\n\n')}

## Links

${list([
  `[Home page](${url('en', '/')}): what Yuzuy does`,
  `[Web app](${appUrl}): create an account and monitors`,
  `[Android app](${playStoreUrl}): Google Play`,
  `[CLI documentation](${cliUrl}): install, sign in, CI and exit codes`,
  `[Source code](${githubUrl}): AGPL-3.0`,
])}

## Guides

${links('en')}

## Spanish

- [Página principal](${url('es', '/')}): ${home.es.description}
${links('es')}
`;
  return new Response(text, { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
};
