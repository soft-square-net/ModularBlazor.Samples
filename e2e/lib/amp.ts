// The official AMP validator, through ContentDesigner's own runner (tools/amp-validator/validate.mjs in the
// ContentDesigner checkout of the workspace), so this suite checks with the same pinned validator as its CI.

import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import * as env from './env.ts';

export interface AmpResult { page: string; status: string; errors: Array<{ line: number; col: number; severity: string; code: string; message: string; specUrl: string | null }> }

let runner: Promise<{ validatePages: (pages: Array<{ name: string; html: string }>) => Promise<AmpResult[]> }> | undefined;

export function validateAmp(name: string, html: string): Promise<AmpResult> {
  runner ??= (async () => {
    const tool = join(env.workspace, 'Module.ContentDesigner', 'tools', 'amp-validator');
    if (!existsSync(join(tool, 'node_modules', 'amphtml-validator')))
      throw new Error(`The AMP validator is not installed: run "npm ci --prefix ${tool}" (README.md).`);
    return import(pathToFileURL(join(tool, 'validate.mjs')).href);
  })();
  return runner.then((r) => r.validatePages([{ name, html }])).then((results) => results[0]);
}
