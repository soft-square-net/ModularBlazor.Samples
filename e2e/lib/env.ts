// Where the suite finds the playground, and the dev accounts it signs in with.
//
// The playground is samples/SeoFlow/playground (its fixed ports are in AppHost.cs). The workspace is the folder that
// holds the platform and module checkouts it loads (samples/SeoFlow/README.md, "The workspace"); the sign-in reads the
// tenant admin's dev password from the platform checkout's identity settings, so no password is written here or printed.

import { readFileSync, existsSync } from 'node:fs';
import { join, resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));

export const repoRoot = resolve(here, '..', '..');

/** The workspace folder: E2E_WORKSPACE, else the folder that holds this repo (the playground's own default). */
export const workspace = resolve(process.env.E2E_WORKSPACE ?? join(repoRoot, '..'));

export const identity = process.env.E2E_IDENTITY_URL ?? 'http://localhost:5090/';
export const api = process.env.E2E_API_URL ?? 'http://localhost:5080/';
export const client = process.env.E2E_CLIENT_URL ?? 'http://localhost:5070/';
export const site = process.env.E2E_SITE_URL ?? 'http://acme.localhost:5085';
export const tenant = 'acme';
/**
 * The identity service's "no tenant" value for the `tenant` parameter (Platform's ConnectEndpoints.PlatformTenant):
 * a platform sign-in, for accounts with a platform role.
 */
export const platform = '~platform';

/** The Blazor client's OAuth client, and its callback on the playground's client port. */
export const oauthClient = 'blazor-client';
export const redirectUri = new URL('authentication/login-callback', client).href;

export interface Account { email: string; password: string }

/** A seeded account of the identity service's Development settings (the platform checkout's appsettings.Development.json). */
export function devAccount(email: string): Account {
  const file = join(workspace, 'Platform', 'src', 'WebApi', 'Identity', 'WebApi.Identity.Server', 'appsettings.Development.json');
  if (!existsSync(file)) throw new Error(`No platform checkout in the workspace ${workspace} (set E2E_WORKSPACE).`);
  const users: Array<{ Email: string; Password?: string }> = JSON.parse(readFileSync(file, 'utf8'))?.Identity?.Seed?.Users ?? [];
  const user = users.find((u) => u.Email?.toLowerCase() === email.toLowerCase());
  if (!user?.Password) throw new Error(`${email} is not a seeded account with a password in ${file}.`);
  return { email: user.Email, password: user.Password };
}

/** The tenant admin: signs in once; everyone else is reached with Act as. */
export const adminEmail = 'acme-admin@modular.local';
/** The platform admin (platform role, no tenant membership): signs in with `tenant: env.platform` only. */
export const platformAdminEmail = 'admin@modular.local';
export const writerEmail = 'writer@modular.local';
export const writerName = 'Wafa Writer';
