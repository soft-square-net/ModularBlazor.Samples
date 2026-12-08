// The Blazor client, driven as a person would: sign in through the identity service's form, Act as, open pages.

import { expect, type Page } from '@playwright/test';
import * as env from './env.ts';

/** Signs the tenant admin in: the client's sign-in page (organisation), then the identity service's form. */
export async function signInAsAdmin(page: Page) {
  const account = env.devAccount(env.adminEmail);
  await page.goto(new URL('login', env.client).href);
  // The client starts in Arabic; the suite reads English labels.
  await page.locator('button[lang=en]').click();
  await page.locator('#tenant').fill(env.tenant);
  await page.locator('button[type=submit]').click();
  await page.waitForURL((url) => url.href.startsWith(env.identity) && url.pathname.startsWith('/Account/Login'));
  await page.locator('#Email').fill(account.email);
  await page.locator('#Password').fill(account.password);
  await page.locator('button[type=submit]').click();
  await page.waitForURL((url) => url.href.startsWith(env.client) && !url.pathname.startsWith('/authentication'));
  await expect(page.getByText('Signed in as')).toBeVisible();
}

/**
 * Opens a page of the client; fails on Blazor's unhandled-error bar. Never waits for "network idle": pages with live
 * updates keep a connection open. The caller's assertions wait for the content.
 */
export async function open(page: Page, path: string) {
  await page.goto(new URL(path, env.client).href);
  await expect(page.locator('main')).toBeVisible();
  await expectNoBlazorError(page);
}

export async function expectNoBlazorError(page: Page) {
  await expect(page.locator('#blazor-error-ui')).toBeHidden();
}

/** Act as (Module.Impersonation's page): choose the member, give the reason, start. */
export async function actAs(page: Page, name: string, reason: string) {
  await open(page, 'impersonation');
  await page.getByText(name, { exact: true }).click();
  await page.getByLabel(/^Reason/).fill(reason);
  await page.getByRole('button', { name: new RegExp(`^(Act as|Start)`, 'i') }).last().click();
  await expect(page.getByText('You are acting as')).toBeVisible();
  await expect(page.getByText('Signed in as').locator('..')).toContainText(name);
}

/** Ends the Act as session from the banner the client shows while acting. */
export async function stopActing(page: Page) {
  await page.getByRole('button', { name: /Return to me/i }).click();
  await expect(page.getByText('You are acting as')).toHaveCount(0);
}
