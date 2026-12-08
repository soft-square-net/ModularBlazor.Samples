// Tokens for the API calls the suite makes: the tenant admin's (authorization code + PKCE, as the Blazor client signs
// in) and, with Act as, the token of the member the admin acts as (Module.Impersonation's ticket, exchanged at the
// identity service as the client does). Never logs a password or a token.

import { createHash, randomBytes } from 'node:crypto';
import * as env from './env.ts';

const b64url = (bytes: Buffer) => bytes.toString('base64').replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_');

/** A minimal cookie jar for one identity session: name=value per host, enough for the login form. */
class Jar {
  private cookies = new Map<string, string>();
  take(response: Response) {
    for (const line of response.headers.getSetCookie()) {
      const [pair] = line.split(';');
      const at = pair.indexOf('=');
      this.cookies.set(pair.slice(0, at).trim(), pair.slice(at + 1).trim());
    }
  }
  header() { return [...this.cookies].map(([k, v]) => `${k}=${v}`).join('; '); }
}

const decode = (s: string) => s.replace(/&amp;/g, '&').replace(/&#x2B;/g, '+').replace(/&#x2F;/g, '/').replace(/&#x3D;/g, '=').replace(/&quot;/g, '"');

/**
 * Signs in with the identity service's login form and returns an access token for the tenant, or, with
 * `env.platform` as the tenant, a platform token (no tenant claim). The identity service gives a platform token only to
 * an account with a platform role (`admin@modular.local`); asking for a tenant the account isn't a member of is refused
 * with `access_denied`, which is why the platform admin can't sign in "for acme".
 */
export async function signIn(account: env.Account, tenant: string = env.tenant): Promise<string> {
  const jar = new Jar();
  const verifier = b64url(randomBytes(32));
  const challenge = b64url(createHash('sha256').update(verifier).digest());
  let url = new URL('connect/authorize', env.identity);
  url.search = new URLSearchParams({
    client_id: env.oauthClient, response_type: 'code', scope: 'openid profile email api', redirect_uri: env.redirectUri,
    code_challenge: challenge, code_challenge_method: 'S256', state: 'e2e', tenant
  }).toString();

  let code: string | null = null;
  for (let hop = 0; hop < 12 && !code; hop++) {
    const response = await fetch(url, { redirect: 'manual', headers: { cookie: jar.header() } });
    jar.take(response);
    if (response.status >= 300 && response.status < 400) {
      const next = new URL(response.headers.get('location')!, url);
      if (next.href.startsWith(env.redirectUri)) {
        code = next.searchParams.get('code');
        if (!code) {
          const why = next.searchParams.get('error_description');
          throw new Error(`The sign-in of ${account.email} (tenant ${tenant}) was refused: ${next.searchParams.get('error') ?? 'no code'}${why ? ` (${why})` : ''}`);
        }
        break;
      }
      url = next;
      continue;
    }
    const html = await response.text();
    if (response.status === 200 && /name="Password"/.test(html)) {
      const token = /name="__RequestVerificationToken" type="hidden" value="([^"]+)"/.exec(html)?.[1] ?? '';
      const returnUrl = decode(/name="ReturnUrl" value="([^"]*)"/.exec(html)?.[1] ?? '');
      const posted = await fetch(url, {
        method: 'POST', redirect: 'manual',
        headers: { cookie: jar.header(), 'content-type': 'application/x-www-form-urlencoded' },
        body: new URLSearchParams({ Email: account.email, Password: account.password, ReturnUrl: returnUrl, __RequestVerificationToken: token })
      });
      jar.take(posted);
      if (posted.status < 300 || posted.status >= 400) throw new Error(`The sign-in of ${account.email} failed (${posted.status}).`);
      url = new URL(posted.headers.get('location')!, url);
      continue;
    }
    throw new Error(`Unexpected answer while signing in ${account.email}: ${response.status} at ${url.pathname}`);
  }
  if (!code) throw new Error(`No authorization code for ${account.email}.`);

  const token = await fetch(new URL('connect/token', env.identity), {
    method: 'POST',
    headers: { 'content-type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams({ grant_type: 'authorization_code', client_id: env.oauthClient, code, redirect_uri: env.redirectUri, code_verifier: verifier })
  });
  if (!token.ok) throw new Error(`The token request for ${account.email} failed (${token.status}).`);
  return (await token.json()).access_token;
}

/** The platform admin's platform token (no tenant): for platform routes such as `/api/dynamicfields/engine`. */
export function signInPlatformAdmin(): Promise<string> {
  return signIn(env.devAccount(env.platformAdminEmail), env.platform);
}

/** Exchanges an impersonation ticket for the acted-as member's token (the client's IdentitySwitch does the same). */
export async function exchangeTicket(ownToken: string, ticket: string): Promise<string> {
  const response = await fetch(new URL('connect/token', env.identity), {
    method: 'POST',
    headers: { 'content-type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams({
      grant_type: 'urn:ietf:params:oauth:grant-type:token-exchange',
      client_id: env.oauthClient,
      subject_token: ownToken,
      subject_token_type: 'urn:ietf:params:oauth:token-type:access_token',
      requested_token_type: 'urn:ietf:params:oauth:token-type:access_token',
      scope: 'openid profile email api',
      impersonation_ticket: ticket
    })
  });
  if (!response.ok) throw new Error(`The identity service refused the Act as exchange (${response.status}): ${await response.text()}`);
  return (await response.json()).access_token;
}

/** The token's claims (no verification: only to read our own user id). */
export function claims(jwt: string): Record<string, unknown> {
  return JSON.parse(Buffer.from(jwt.split('.')[1], 'base64url').toString('utf8'));
}
