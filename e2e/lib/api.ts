// A small JSON client for the WebApi: a bearer token, the tenant header, and errors that say what was asked.

import * as env from './env.ts';

export class ApiError extends Error {
  status: number;
  body: string;
  constructor(status: number, method: string, path: string, body: string) {
    super(`${method} ${path} -> ${status}: ${body.slice(0, 800)}`);
    this.status = status;
    this.body = body;
  }
}

export class Api {
  token: string;
  tenant: string;
  constructor(token: string, tenant = env.tenant) {
    this.token = token;
    this.tenant = tenant;
  }

  async send<T = any>(method: string, path: string, body?: unknown, { allow = [] as number[] } = {}): Promise<{ status: number; json: T; text: string }> {
    const response = await fetch(new URL(path.replace(/^\//, ''), env.api), {
      method,
      headers: {
        authorization: `Bearer ${this.token}`,
        'x-tenant': this.tenant,
        accept: 'application/json',
        'accept-language': 'en',
        ...(body === undefined ? {} : { 'content-type': 'application/json' })
      },
      body: body === undefined ? undefined : JSON.stringify(body)
    });
    const text = await response.text();
    if (!response.ok && !allow.includes(response.status)) throw new ApiError(response.status, method, path, text);
    let json: any = null;
    try { json = text ? JSON.parse(text) : null; } catch { /* not JSON */ }
    return { status: response.status, json, text };
  }

  get = <T = any>(path: string, o?: { allow?: number[] }) => this.send<T>('GET', path, undefined, o).then((r) => r.json);
  post = <T = any>(path: string, body: unknown = {}, o?: { allow?: number[] }) => this.send<T>('POST', path, body, o).then((r) => r.json);
  put = <T = any>(path: string, body: unknown, o?: { allow?: number[] }) => this.send<T>('PUT', path, body, o).then((r) => r.json);
}

/** Retries a probe until it returns a truthy value (a module still starting, a cache still warming). */
export async function eventually<T>(what: string, probe: () => Promise<T | null | undefined | false>, seconds = 60): Promise<T> {
  const deadline = Date.now() + seconds * 1000;
  let last: unknown;
  while (Date.now() < deadline) {
    try {
      const value = await probe();
      if (value) return value;
    } catch (error) { last = error; }
    await new Promise((r) => setTimeout(r, 1500));
  }
  throw new Error(`Timed out after ${seconds} s waiting for ${what}.${last ? ` Last error: ${(last as Error).message ?? last}` : ''}`);
}
