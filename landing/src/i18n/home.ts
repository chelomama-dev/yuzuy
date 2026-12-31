import type { GuideId } from './guides';
import type { Lang } from './ui';

export const appUrl = 'https://app.getyuzuy.com';
export const accessTokensUrl = `${appUrl}/access-tokens`;
export const playStoreUrl = 'https://play.google.com/store/apps/details?id=dev.chelomama.yuzuy';
export const githubUrl = 'https://github.com/chelomama-dev/yuzuy';
export const cliUrl = `${githubUrl}/blob/main/cli/README.md`;
/** Same version as the install command in cli/README.md: change both when a CLI release is published. */
export const cliInstall = `curl -fsSL ${githubUrl}/releases/download/cli-v0.1.0/install.sh | sh`;

type Tone = 'down' | 'degraded' | 'notice';

interface HomeCopy {
  title: string;
  description: string;
  /** One paragraph that says what Yuzuy is without the rest of the page. Also used in llms.txt. */
  summary: string;
  hero: {
    good: [string, string];
    bad: [string, string];
    goodVerdict: string;
    badVerdict: string;
    lead: string;
    signUp: string;
    terminal: string;
  };
  detects: {
    title: string;
    lead: string;
    columns: [string, string, string, string];
    rows: { failure: string; basic: string; yuzuy: string; verdict: string; tone: Tone }[];
  };
  incident: {
    title: string;
    lead: string;
    steps: { title: string; text: string }[];
    exampleTitle: string;
    before: string;
    now: string;
    exampleNote: string;
  };
  terminal: {
    title: string;
    lead: string;
    copy: string;
    copied: string;
    windows: string;
    signIn: [string, string, string];
    session: string;
    ciTitle: string;
    ciText: string;
    agentTitle: string;
    agentText: string;
    docs: string;
  };
  plan: {
    title: string;
    lead: string;
    includesTitle: string;
    includes: string[];
    missingTitle: string;
    missing: string[];
  };
  security: { title: string; items: { title: string; text: string }[]; privacy: string };
  faqTitle: string;
  faq: { question: string; answer: string; guide?: GuideId }[];
  readMore: string;
  guidesTitle: string;
  close: { title: string; lead: string; elsewhere: string; android: string; code: string };
}

/**
 * The home page in both languages, also the source of its structured data and of llms.txt. Limits must match
 * FreePlanLimits.cs, and terminal output must be what the CLI prints.
 */
export const home: Record<Lang, HomeCopy> = {
  es: {
    title: 'Yuzuy: monitorización de APIs y webs, gratis y open source',
    description:
      'Detecta los errores que tu API esconde tras un 200 OK, además de caídas, lentitud, certificados SSL y backups que no llegan. Gratis, en web, Android y terminal.',
    summary:
      'Yuzuy es un servicio open source de monitorización de APIs, webs y tareas programadas para desarrolladores y equipos pequeños. Comprueba el contenido de cada respuesta, no solo el código HTTP, y avisa por email y push cuando algo falla, va lento o tiene el certificado SSL a punto de caducar. Es gratis y se usa desde la web, Android y la terminal.',
    hero: {
      good: ['Las dos dicen', '200 OK.'],
      bad: ['Una está', 'rota.'],
      goodVerdict: 'Funciona',
      badVerdict: 'Caído: $.status debería ser "ok"',
      lead: 'Yuzuy comprueba lo que responden tus APIs y webs, no solo que respondan, y te avisa cuando algo falla. Gratis y open source.',
      signUp: 'Crear cuenta gratis',
      terminal: 'Terminal',
    },
    detects: {
      title: 'Lo que un ping da por bueno',
      lead: 'Un monitor básico pregunta si el servidor contesta. Tú decides qué tiene que contestar, y Yuzuy lo comprueba cada 5 minutos.',
      columns: ['Fallo', 'Un monitor básico', 'Yuzuy', 'Estado'],
      rows: [
        { failure: 'Error dentro del JSON', basic: '200 OK', yuzuy: '$.status es "error" y esperabas "ok"', verdict: 'Caído', tone: 'down' },
        { failure: 'HTML donde había JSON', basic: '200 OK', yuzuy: 'Content-Type no contiene application/json', verdict: 'Caído', tone: 'down' },
        { failure: 'Respuesta cada vez más lenta', basic: '200 OK', yuzuy: 'Tarda 1240 ms y tu máximo es 800 ms', verdict: 'Degradado', tone: 'degraded' },
        { failure: 'Certificado SSL a punto de caducar', basic: '200 OK', yuzuy: 'Quedan 7 días', verdict: 'Aviso', tone: 'notice' },
        { failure: 'El backup de anoche no se hizo', basic: 'No hay URL que mirar', yuzuy: 'La señal de las 03:00 no ha llegado', verdict: 'Caído', tone: 'down' },
      ],
    },
    incident: {
      title: 'Ves qué ha cambiado, no solo que algo falla',
      lead: 'La alerta te lleva a la incidencia, con la última respuesta buena junto a la que falló.',
      steps: [
        { title: 'Lo confirma', text: 'Si una comprobación falla, la repite unos segundos después antes de darla por caída.' },
        { title: 'Avisa a tu equipo', text: 'Email y push en Android, al fallar y al recuperarse. Cada persona elige sus horas de silencio.' },
        { title: 'Alguien se ocupa', text: 'Quien confirma la incidencia aparece en ella, y el resto sabe que ya está en marcha.' },
      ],
      exampleTitle: '¿Y si solo va lento? Mira en qué fase',
      before: 'Antes',
      now: 'Ahora',
      exampleNote: 'Ejemplo de dos comprobaciones del mismo monitor. La conexión tarda lo mismo: el problema está en el servidor.',
    },
    terminal: {
      title: 'También en tu terminal, en tu CI y con tu agente de IA',
      lead: 'La CLI de Yuzuy es un solo binario para Linux, macOS y Windows. Crea monitores, lanza comprobaciones y consulta incidencias.',
      copy: 'Copiar',
      copied: 'Copiado',
      windows: 'En Windows, descarga el .zip de la página de versiones.',
      signIn: ['Después, crea un ', 'token de acceso', ' y ejecuta yuzuy login.'],
      session: 'Ejemplo de una comprobación con la CLI',
      ciTitle: 'Comprueba cada despliegue',
      ciText: 'Si el monitor queda caído o degradado, el comando sale con código 5 y el pipeline se detiene.',
      agentTitle: 'Que tu agente investigue',
      agentText: 'La CLI incluye una skill para agentes como Claude Code, salida en JSON y tokens de solo lectura.',
      docs: 'Documentación de la CLI',
    },
    plan: {
      title: 'Gratis y sin tarjeta',
      lead: 'Hay un único plan. Esto es lo que incluye, y lo que todavía no hace.',
      includesTitle: 'Incluye',
      includes: [
        '20 monitores por equipo, tareas programadas incluidas',
        'Comprobaciones desde cada 5 minutos, día y noche',
        'Aserciones de JSONPath, regex, cabeceras, latencia y SSL',
        'Alertas por email, push en Android, Discord, Slack y webhooks',
        'Hasta 20 personas por equipo, con roles y proyectos',
        '10 comprobaciones manuales al día por persona',
      ],
      missingTitle: 'Todavía no',
      missing: [
        'Avisos en Telegram o por SMS',
        'Página de estado pública',
        'App para iPhone',
        'Comprobaciones desde varias regiones: salen todas de Francia',
        'Intervalos de menos de 5 minutos',
      ],
    },
    security: {
      title: 'Cuidamos las claves de tu API',
      items: [
        { title: 'Cifradas', text: 'Las cabeceras y los cuerpos de tus peticiones se guardan cifrados y no vuelven a mostrarse en los listados ni en los registros.' },
        { title: 'Solo para tu equipo', text: 'Cada monitor pertenece a un equipo. Para cualquier otra persona, no existe.' },
        { title: 'Sin acceso a redes privadas', text: 'Cada IP se valida antes de conectar, también tras una redirección, para que nadie use Yuzuy contra una red interna.' },
        { title: 'Sin anuncios ni rastreadores', text: 'El código es público (AGPL-3.0) y puedes borrar tu cuenta y tus datos cuando quieras.' },
      ],
      privacy: 'Política de privacidad',
    },
    faqTitle: 'Preguntas frecuentes',
    faq: [
      { question: '¿Qué es Yuzuy?', answer: 'Yuzuy es un servicio open source que vigila APIs, webs y tareas programadas las 24 horas. Comprueba el código HTTP, el contenido de la respuesta, la latencia y el certificado SSL, y avisa a tu equipo por email, push en Android, Discord o Slack.' },
      { question: '¿Cuánto cuesta?', answer: 'Nada. Hoy hay un único plan, gratuito y sin tarjeta: 20 monitores por equipo, comprobados desde cada 5 minutos. No hay planes de pago.' },
      { question: '¿Cómo detecta un error si mi API devuelve 200 OK?', answer: 'Tú defines qué debe cumplir la respuesta: por ejemplo, que $.status sea "ok", que exista un campo o que la cabecera Content-Type contenga application/json. Si no se cumple, el monitor pasa a caído o degradado, según la severidad que elijas.', guide: 'hiddenErrors' },
      { question: '¿Puede vigilar un cron o un backup?', answer: 'Sí, con un heartbeat. Yuzuy te da una URL secreta y tu tarea la llama al terminar. Si avisa de un fallo o la llamada no llega a tiempo, recibes una alerta. Cuenta dentro de los 20 monitores.' },
      { question: '¿Avisa cuando va a caducar un certificado SSL?', answer: 'Sí, cuando quedan 14, 7 y 1 día. No hay que activar nada: basta con que la URL del monitor sea https.', guide: 'ssl' },
      { question: '¿Lo puede usar un agente de IA?', answer: 'Sí. La CLI devuelve JSON con --json, tiene códigos de salida estables e incluye una skill que se instala con yuzuy skill. Dale un token de solo lectura si no tiene que cambiar nada.' },
      { question: '¿Puedo vigilar una API privada?', answer: 'Las comprobaciones automáticas solo llegan a direcciones públicas. Desde la app de Android puedes lanzar una prueba manual con tu propia conexión, por ejemplo dentro de una VPN.' },
      { question: '¿Puedo instalar Yuzuy en mi servidor?', answer: 'Hoy no de forma sencilla. El código es público, pero depende de servicios de Azure y no hay una guía de instalación.' },
      { question: '¿En qué se diferencia de UptimeRobot?', answer: 'Yuzuy incluye gratis la validación de respuestas de API, los certificados SSL, los avisos de lentitud y los heartbeats, que UptimeRobot reserva a sus planes de pago. UptimeRobot ofrece más monitores gratis, más integraciones e intervalos más cortos.', guide: 'uptimerobot' },
    ],
    readMore: 'Leer la guía',
    guidesTitle: 'Guías',
    close: {
      title: 'Pon a prueba tu primera API',
      lead: 'Pega su URL o un comando cURL y elige qué debe responder.',
      elsewhere: 'O empieza desde aquí',
      android: 'App para Android',
      code: 'Código en GitHub',
    },
  },
  en: {
    title: 'Yuzuy: free, open source API and website monitoring',
    description:
      'Catch the errors your API hides behind a 200 OK, plus outages, slow responses, expiring SSL certificates and missed backups. Free on the web, Android and CLI.',
    summary:
      'Yuzuy is an open source monitoring service for APIs, websites and scheduled jobs, made for developers and small teams. It checks the content of every response, not just the HTTP status, and alerts by email and push when something fails, slows down or has an SSL certificate about to expire. It is free and works on the web, on Android and in the terminal.',
    hero: {
      good: ['Both say', '200 OK.'],
      bad: ['One is', 'broken.'],
      goodVerdict: 'Works',
      badVerdict: 'Down: $.status should be "ok"',
      lead: 'Yuzuy checks what your APIs and websites answer, not just that they answer, and alerts you when something is wrong. Free and open source.',
      signUp: 'Create a free account',
      terminal: 'Terminal',
    },
    detects: {
      title: 'What a ping calls healthy',
      lead: 'A basic monitor asks whether the server answers. You decide what the answer has to be, and Yuzuy checks it every 5 minutes.',
      columns: ['Failure', 'A basic monitor', 'Yuzuy', 'Status'],
      rows: [
        { failure: 'An error inside the JSON', basic: '200 OK', yuzuy: '$.status is "error" and you expected "ok"', verdict: 'Down', tone: 'down' },
        { failure: 'HTML where there was JSON', basic: '200 OK', yuzuy: 'Content-Type does not contain application/json', verdict: 'Down', tone: 'down' },
        { failure: 'Responses getting slower', basic: '200 OK', yuzuy: 'Takes 1240 ms and your maximum is 800 ms', verdict: 'Degraded', tone: 'degraded' },
        { failure: 'An SSL certificate about to expire', basic: '200 OK', yuzuy: '7 days left', verdict: 'Warning', tone: 'notice' },
        { failure: "Last night's backup never ran", basic: 'No URL to look at', yuzuy: 'The 03:00 ping has not arrived', verdict: 'Down', tone: 'down' },
      ],
    },
    incident: {
      title: 'See what changed, not just that something failed',
      lead: 'The alert takes you to the incident, with the last good response next to the one that failed.',
      steps: [
        { title: 'It confirms', text: 'When a check fails, Yuzuy repeats it a few seconds later before calling it down.' },
        { title: 'It alerts your team', text: 'Email and push on Android, when it fails and when it recovers. Everyone sets their own quiet hours.' },
        { title: 'Someone takes it', text: 'Whoever acknowledges the incident shows up on it, so the rest know it is being handled.' },
      ],
      exampleTitle: 'Only slow? See which phase',
      before: 'Before',
      now: 'Now',
      exampleNote: 'Example of two checks of the same monitor. Connecting takes as long as before: the problem is in the server.',
    },
    terminal: {
      title: 'Also in your terminal, your CI and your AI agent',
      lead: 'The Yuzuy CLI is a single binary for Linux, macOS and Windows. Create monitors, run checks and look into incidents.',
      copy: 'Copy',
      copied: 'Copied',
      windows: 'On Windows, download the .zip from the releases page.',
      signIn: ['Then create an ', 'access token', ' and run yuzuy login.'],
      session: 'Example of a check with the CLI',
      ciTitle: 'Check every deployment',
      ciText: 'If the monitor ends up down or degraded, the command exits with code 5 and the pipeline stops.',
      agentTitle: 'Let your agent investigate',
      agentText: 'The CLI comes with a skill for agents like Claude Code, JSON output and read-only tokens.',
      docs: 'CLI documentation',
    },
    plan: {
      title: 'Free, no card required',
      lead: 'There is a single plan. This is what it includes, and what it does not do yet.',
      includesTitle: 'Included',
      includes: [
        '20 monitors per team, scheduled jobs included',
        'Checks as often as every 5 minutes, day and night',
        'JSONPath, regex, header, latency and SSL assertions',
        'Alerts by email, push on Android, Discord, Slack and webhooks',
        'Up to 20 people per team, with roles and projects',
        '10 manual checks a day per person',
      ],
      missingTitle: 'Not yet',
      missing: [
        'Alerts in Telegram or by SMS',
        'A public status page',
        'An iPhone app',
        'Checks from several regions: they all run from France',
        'Intervals under 5 minutes',
      ],
    },
    security: {
      title: 'We look after your API keys',
      items: [
        { title: 'Encrypted', text: 'The headers and bodies of your requests are stored encrypted, and never appear in listings or logs.' },
        { title: 'Only for your team', text: 'Every monitor belongs to a team. For anyone else, it does not exist.' },
        { title: 'No way into private networks', text: 'Every IP is validated before connecting, redirects included, so nobody can point Yuzuy at an internal network.' },
        { title: 'No ads or trackers', text: 'The code is public (AGPL-3.0), and you can delete your account and your data at any time.' },
      ],
      privacy: 'Privacy policy',
    },
    faqTitle: 'Frequently asked questions',
    faq: [
      { question: 'What is Yuzuy?', answer: 'Yuzuy is an open source service that watches APIs, websites and scheduled jobs around the clock. It checks the HTTP status, the content of the response, the latency and the SSL certificate, and alerts your team by email, push on Android, Discord or Slack.' },
      { question: 'How much does it cost?', answer: 'Nothing. There is a single plan today, free and with no card required: 20 monitors per team, checked as often as every 5 minutes. There are no paid plans.' },
      { question: 'How does it catch an error when my API returns 200 OK?', answer: 'You define what the response must meet: for example, that $.status is "ok", that a field exists or that the Content-Type header contains application/json. If it does not, the monitor becomes down or degraded, depending on the severity you choose.', guide: 'hiddenErrors' },
      { question: 'Can it watch a cron job or a backup?', answer: 'Yes, with a heartbeat. Yuzuy gives you a secret URL and your job calls it when it finishes. If it reports a failure or the call does not arrive in time, you get an alert. It counts towards the 20 monitors.' },
      { question: 'Does it warn me before an SSL certificate expires?', answer: 'Yes, when 14, 7 and 1 day are left. There is nothing to turn on, as long as the URL of the monitor is https.', guide: 'ssl' },
      { question: 'Can an AI agent use it?', answer: 'Yes. The CLI returns JSON with --json, has stable exit codes and includes a skill you install with yuzuy skill. Give the agent a read-only token unless it has to change something.' },
      { question: 'Can I monitor a private API?', answer: 'Automatic checks only reach public addresses. From the Android app you can run a manual test over your own connection, for example inside a VPN.' },
      { question: 'Can I install Yuzuy on my own server?', answer: 'Not easily today. The code is public, but it depends on Azure services and there is no installation guide.' },
      { question: 'How is it different from UptimeRobot?', answer: 'Yuzuy includes API response validation, SSL certificates, slow response alerts and heartbeats for free, which UptimeRobot keeps for its paid plans. UptimeRobot offers more free monitors, more integrations and shorter intervals.', guide: 'uptimerobot' },
    ],
    readMore: 'Read the guide',
    guidesTitle: 'Guides',
    close: {
      title: 'Put your first API to the test',
      lead: 'Paste its URL or a cURL command and choose what it has to answer.',
      elsewhere: 'Or start here',
      android: 'Android app',
      code: 'Code on GitHub',
    },
  },
};
