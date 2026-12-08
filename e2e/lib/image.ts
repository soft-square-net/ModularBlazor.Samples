// The lead image the story needs (the JSON-LD's image, and the SEO policy's lead image width): a 1200 x 675 PNG drawn
// here, so the repo holds no binary, uploaded to a public folder of Storage.

import { deflateSync } from 'node:zlib';
import { Api } from './api.ts';
import * as env from './env.ts';

const crcTable = Array.from({ length: 256 }, (_, n) => {
  let c = n;
  for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});
const crc32 = (buf: Buffer) => {
  let c = 0xffffffff;
  for (const b of buf) c = crcTable[(c ^ b) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
};
const chunk = (type: string, data: Buffer) => {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(body));
  return Buffer.concat([len, body, crc]);
};

/** A sea-and-sky gradient, width x height, as PNG bytes. */
export function harborPng(width = 1200, height = 675): Buffer {
  const rows: Buffer[] = [];
  for (let y = 0; y < height; y++) {
    const row = Buffer.alloc(1 + width * 3);
    const sea = y > height * 0.6;
    for (let x = 0; x < width; x++) {
      const t = x / width;
      row[1 + x * 3] = sea ? 20 : 120 + 80 * t;
      row[2 + x * 3] = sea ? 70 + 40 * t : 170 + 50 * t;
      row[3 + x * 3] = sea ? 130 + 60 * t : 230;
    }
    rows.push(row);
  }
  const header = Buffer.alloc(13);
  header.writeUInt32BE(width, 0); header.writeUInt32BE(height, 4);
  header[8] = 8; header[9] = 2; // 8-bit RGB
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk('IHDR', header), chunk('IDAT', deflateSync(Buffer.concat(rows))), chunk('IEND', Buffer.alloc(0))
  ]);
}

/** Uploads the image into the public folder "e2e-smoke" (made public once) and returns its file id. */
export async function uploadLeadImage(api: Api, name: string): Promise<string> {
  const root = (await api.get('/api/storage/roots')).files;
  const items = await api.get(`/api/storage/folders/${root.id}/items`);
  const list: any[] = Array.isArray(items) ? items : items.items ?? [];
  let folder = list.find((i) => i.name === 'e2e-smoke');
  if (!folder) folder = await api.post('/api/storage/folders', { parentId: root.id, name: 'e2e-smoke', numberIfTaken: false });
  await api.put(`/api/storage/items/${folder.id}/sharing/public`, { public: true });

  const bytes = harborPng();
  const upload = await api.post('/api/storage/uploads', { folderId: folder.id, name, size: bytes.length, contentType: 'image/png', conflict: 'KeepBoth' });
  const form = new FormData();
  form.append('chunk', new Blob([new Uint8Array(bytes)], { type: 'application/octet-stream' }), name);
  const response = await fetch(new URL(`api/storage/uploads/${upload.id}/chunks?offset=0`, env.api), {
    method: 'PUT', body: form, headers: { authorization: `Bearer ${api.token}`, 'x-tenant': api.tenant }
  });
  if (!response.ok) throw new Error(`Uploading ${name} failed (${response.status}): ${await response.text()}`);
  const file = await api.post(`/api/storage/uploads/${upload.id}/complete`);
  return file.id;
}
