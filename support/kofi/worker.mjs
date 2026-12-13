const validAlias = alias => typeof alias === "string" && alias.trim().length > 0 &&
  alias.length <= 80 && !/[\p{Cc}\p{Cf}]/u.test(alias);
const encoder = new TextEncoder();
const maxBody = 16 * 1024;

async function matchesToken(expected, supplied) {
  if (typeof supplied !== "string" || supplied.length > 512) return false;
  const hashes = await Promise.all([expected, supplied].map(
    token => crypto.subtle.digest("SHA-256", encoder.encode(token))));
  const [left, right] = hashes.map(hash => new Uint8Array(hash));
  let mismatch = 0;
  for (let i = 0; i < left.length; i++) mismatch |= left[i] ^ right[i];
  return mismatch === 0;
}

async function readEvent(request) {
  const reader = request.body?.getReader();
  if (!reader) throw new Error("Missing body");
  const decoder = new TextDecoder("utf-8", { fatal: true });
  let size = 0;
  let body = "";
  try {
    while (true) {
      const { value, done } = await reader.read();
      if (done) break;
      size += value.byteLength;
      if (size > maxBody) throw new Error("Body exceeds limit");
      body += decoder.decode(value, { stream: true });
    }
    return JSON.parse(new URLSearchParams(body + decoder.decode()).get("data"));
  } finally {
    await reader.cancel();
  }
}

export default {
  async fetch(request, env) {
    const { pathname } = new URL(request.url);
    if (request.method === "GET" && pathname === "/supporters.json") {
      const { results } = await env.DB.prepare(
        `SELECT DISTINCT c.alias FROM donations d JOIN credit_optins c USING(message_id)
         WHERE d.approved = 1 AND c.granted <= unixepoch() AND c.expires > unixepoch()
         ORDER BY c.alias LIMIT 500`
      ).all();
      return Response.json({ supporters: results.map(row => row.alias).filter(validAlias) }, {
        headers: { "Cache-Control": "no-store" }
      });
    }
    if (request.method !== "POST" || pathname !== "/webhooks/kofi") return new Response(null, { status: 404 });
    if (!env.KOFI_VERIFICATION_TOKEN) return new Response(null, { status: 503 });

    let event;
    try { event = await readEvent(request); }
    catch { return new Response(null, { status: 400 }); }
    if (!await matchesToken(env.KOFI_VERIFICATION_TOKEN, event?.verification_token))
      return new Response(null, { status: 403 });

    if (event.type === "Donation" && event.is_public === true &&
        typeof event.message_id === "string" && /^[A-Za-z0-9-]{1,128}$/.test(event.message_id)) {
      await env.DB.prepare("INSERT OR IGNORE INTO donations (message_id, alias) VALUES (?, ?)")
        .bind(event.message_id, "").run();
    }
    return new Response(null, { status: 200 });
  }
};
