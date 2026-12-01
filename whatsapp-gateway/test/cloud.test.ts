import assert from "node:assert/strict";
import { createHmac, randomBytes } from "node:crypto";
import { mkdtempSync } from "node:fs";
import type { AddressInfo } from "node:net";
import { tmpdir } from "node:os";
import path from "node:path";
import { after, before, test } from "node:test";
import pino from "pino";
import { FakeAdapter } from "../src/adapters/fakeAdapter.ts";
import { digitsOf, kindOfCloud, textOf, verifySignature } from "../src/adapters/cloudApiAdapter.ts";
import type { GatewayConfig } from "../src/config.ts";
import type { EventEnvelope } from "../src/contract.ts";
import { createGateway, type Gateway } from "../src/gateway.ts";

const TOKEN = "test-token";
const APP_SECRET = "app-secret";
const VERIFY = "verify-me";
const SESSION = "77";
const PHONE_ID = "1098765";
const WABA = "555000";

const events: EventEnvelope[] = [];
const graphCalls: { url: string; method: string; body?: unknown }[] = [];
let gateway: Gateway;
let baseUrl: string;
let graphFails = false;

const dir = mkdtempSync(path.join(tmpdir(), "gateway-cloud-"));

const config: GatewayConfig = {
  port: 0,
  mode: "fake",
  apiToken: TOKEN,
  coreWebhookUrl: "http://core.test/events",
  webhookSecret: "secret",
  dataDir: dir,
  mediaDir: path.join(dir, "media"),
  encryptionKey: randomBytes(32),
  sendIntervalMs: 5,
  syncFullHistory: false,
  logLevel: "silent",
  outboxPollMs: 20,
  outboxMaxBackoffMs: 100,
  metaGraphUrl: "http://graph.test/v21.0"
};

const coreFetcher = (async (_url: string, init: RequestInit) => {
  events.push(JSON.parse(String(init.body)) as EventEnvelope);
  return new Response(null, { status: 202 });
}) as typeof fetch;

const graphFetcher = (async (input: string | URL, init?: RequestInit) => {
  const url = String(input);
  const method = init?.method ?? "GET";
  let body: unknown;
  if (typeof init?.body === "string") {
    body = JSON.parse(init.body);
  } else if (init?.body instanceof FormData) {
    body = "form";
  }
  graphCalls.push({ url, method, body });

  if (graphFails) {
    return new Response(JSON.stringify({ error: { message: "invalid token" } }), { status: 401 });
  }
  if (url.endsWith(`/${PHONE_ID}?fields=display_phone_number,verified_name`)) {
    return Response.json({ display_phone_number: "+55 11 4000-0000", verified_name: "Loja" });
  }
  if (url.endsWith(`/${PHONE_ID}/messages`) && method === "POST") {
    return Response.json({ messages: [{ id: "wamid.SENT1" }] });
  }
  if (url.includes(`/${WABA}/message_templates`)) {
    return Response.json({
      data: [{ name: "boas_vindas", language: "pt_BR", status: "APPROVED", category: "UTILITY", components: [{ type: "BODY", text: "Olá {{1}}" }] }]
    });
  }
  if (url.endsWith("/media-abc")) {
    return Response.json({ url: "http://cdn.test/file-abc", mime_type: "image/jpeg" });
  }
  if (url === "http://cdn.test/file-abc") {
    return new Response(new Uint8Array([1, 2, 3]), { status: 200 });
  }
  return new Response("{}", { status: 404 });
}) as typeof fetch;

async function call(method: string, route: string, body?: unknown, headers: Record<string, string> = {}): Promise<Response> {
  return fetch(`${baseUrl}${route}`, {
    method,
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${TOKEN}`, ...headers },
    body: body === undefined ? undefined : typeof body === "string" ? body : JSON.stringify(body)
  });
}

async function waitFor<T>(probe: () => T | undefined, timeoutMs = 3000): Promise<T> {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    const value = probe();
    if (value !== undefined) {
      return value;
    }
    await new Promise((resolve) => setTimeout(resolve, 20));
  }
  throw new Error("condition not met in time");
}

function signed(payload: unknown, secret = APP_SECRET): { body: string; signature: string } {
  const body = JSON.stringify(payload);
  return { body, signature: `sha256=${createHmac("sha256", secret).update(body).digest("hex")}` };
}

function webhook(message: Record<string, unknown>) {
  return {
    object: "whatsapp_business_account",
    entry: [
      {
        id: WABA,
        changes: [
          {
            field: "messages",
            value: {
              messaging_product: "whatsapp",
              metadata: { display_phone_number: "554000", phone_number_id: PHONE_ID },
              contacts: [{ profile: { name: "Maria" }, wa_id: "5511988887777" }],
              messages: [message]
            }
          }
        ]
      }
    ]
  };
}

before(async () => {
  gateway = createGateway(config, pino({ level: "silent" }), {
    databaseFile: ":memory:",
    fake: new FakeAdapter({ pairingDelayMs: 20, statusDelayMs: 5 }),
    fetcher: coreFetcher,
    graphFetcher
  });
  const server = await gateway.start();
  baseUrl = `http://127.0.0.1:${(server.address() as AddressInfo).port}`;
});

after(async () => {
  await gateway.stop();
});

test("cloud config requires app secret and verify token", async () => {
  const response = await call("PUT", `/v1/sessions/${SESSION}/cloud`, { phoneNumberId: PHONE_ID, accessToken: "tok" });
  assert.equal(response.status, 400);
  assert.deepEqual(await response.json(), { error: "appSecret_required" });
});

test("configured session connects through the Graph API and reports cloud capabilities", async () => {
  const saved = await call("PUT", `/v1/sessions/${SESSION}/cloud`, {
    phoneNumberId: PHONE_ID,
    businessAccountId: WABA,
    accessToken: "tok",
    appSecret: APP_SECRET,
    verifyToken: VERIFY
  });
  assert.equal(saved.status, 204);

  await call("POST", `/v1/sessions/${SESSION}/connect`);
  const connected = await waitFor(() => {
    const event = events.find((item) => item.event.type === "connection.update" && item.event.sessionId === SESSION && item.event.status === "connected");
    return event;
  });
  assert.equal((connected.event as { phoneNumber?: string }).phoneNumber, "551140000000");

  const capabilities = await (await call("GET", `/v1/sessions/${SESSION}/capabilities`)).json();
  assert.equal(capabilities.channelType, "cloud");
  assert.equal(capabilities.serviceWindow, true);
  assert.equal(capabilities.editMessage, false);

  const other = await (await call("GET", "/v1/sessions/other/capabilities")).json();
  assert.equal(other.channelType, "unmess");
});

test("text, quoted and template messages are sent in Graph format", async () => {
  graphCalls.length = 0;
  const text = await call("POST", `/v1/sessions/${SESSION}/messages`, { to: "5511988887777@c.us", text: "Oi", quotedMessageId: "wamid.Q" });
  assert.equal(text.status, 200);
  assert.deepEqual(await text.json(), { messageId: "wamid.SENT1", chatId: "5511988887777@s.whatsapp.net" });
  const sent = graphCalls.find((item) => item.url.endsWith(`/${PHONE_ID}/messages`));
  assert.deepEqual(sent?.body, {
    messaging_product: "whatsapp",
    recipient_type: "individual",
    to: "5511988887777",
    context: { message_id: "wamid.Q" },
    type: "text",
    text: { body: "Oi", preview_url: false }
  });

  graphCalls.length = 0;
  const template = await call("POST", `/v1/sessions/${SESSION}/messages`, {
    to: "5511988887777",
    template: { name: "boas_vindas", language: "pt_BR", components: [{ type: "body", parameters: [{ type: "text", text: "Maria" }] }] }
  });
  assert.equal(template.status, 200);
  assert.deepEqual((graphCalls[0]?.body as { template: unknown }).template, {
    name: "boas_vindas",
    language: { code: "pt_BR" },
    components: [{ type: "body", parameters: [{ type: "text", text: "Maria" }] }]
  });
});

test("edit is refused for the official channel", async () => {
  const response = await call("PUT", `/v1/sessions/${SESSION}/messages/wamid.X`, { chatId: "5511@s.whatsapp.net", text: "novo" });
  assert.equal(response.status, 422);
  assert.deepEqual(await response.json(), { error: "not_supported_by_channel" });
});

test("templates come from the business account", async () => {
  const templates = await (await call("GET", `/v1/sessions/${SESSION}/templates`)).json();
  assert.equal(templates.length, 1);
  assert.equal(templates[0].name, "boas_vindas");
  assert.deepEqual(await (await call("GET", "/v1/sessions/other/templates")).json(), []);
});

test("webhook verification echoes the challenge only for a known token", async () => {
  const ok = await fetch(`${baseUrl}/webhooks/meta?hub.mode=subscribe&hub.verify_token=${VERIFY}&hub.challenge=12345`);
  assert.equal(ok.status, 200);
  assert.equal(await ok.text(), "12345");

  const denied = await fetch(`${baseUrl}/webhooks/meta?hub.mode=subscribe&hub.verify_token=wrong&hub.challenge=1`);
  assert.equal(denied.status, 403);
});

test("webhook with a bad signature is rejected", async () => {
  const { body } = signed(webhook({ from: "5511988887777", id: "wamid.BAD", timestamp: "1700000000", type: "text", text: { body: "x" } }));
  const response = await fetch(`${baseUrl}/webhooks/meta`, {
    method: "POST",
    headers: { "Content-Type": "application/json", "X-Hub-Signature-256": "sha256=deadbeef" },
    body
  });
  assert.equal(response.status, 401);
});

test("signed inbound text becomes a message.received event", async () => {
  const { body, signature } = signed(
    webhook({ from: "5511988887777", id: "wamid.IN1", timestamp: "1700000000", type: "text", text: { body: "Quero o Argo" }, context: { id: "wamid.SENT1" } })
  );
  const response = await fetch(`${baseUrl}/webhooks/meta`, { method: "POST", headers: { "Content-Type": "application/json", "X-Hub-Signature-256": signature }, body });
  assert.equal(response.status, 200);

  const received = await waitFor(() => events.find((item) => item.event.type === "message.received" && (item.event as { message: { id: string } }).message.id === "wamid.IN1"));
  const message = (received.event as unknown as { message: Record<string, unknown> }).message;
  assert.equal(message.chatId, "5511988887777@s.whatsapp.net");
  assert.equal(message.text, "Quero o Argo");
  assert.equal(message.pushName, "Maria");
  assert.equal(message.quotedMessageId, "wamid.SENT1");
  assert.equal(message.kind, "text");
});

test("inbound media is downloaded to the media store", async () => {
  const { body, signature } = signed(
    webhook({ from: "5511988887777", id: "wamid.IMG", timestamp: "1700000001", type: "image", image: { id: "media-abc", mime_type: "image/jpeg", caption: "foto" } })
  );
  await fetch(`${baseUrl}/webhooks/meta`, { method: "POST", headers: { "Content-Type": "application/json", "X-Hub-Signature-256": signature }, body });

  const received = await waitFor(() => events.find((item) => item.event.type === "message.received" && (item.event as { message: { id: string } }).message.id === "wamid.IMG"));
  const message = (received.event as unknown as { message: { media?: { ref: string; mimetype: string }; text: string; kind: string } }).message;
  assert.equal(message.kind, "image");
  assert.equal(message.text, "foto");
  assert.equal(message.media?.mimetype, "image/jpeg");
  assert.match(message.media?.ref ?? "", /^77\/wamid_IMG\.jpg$/);
});

test("delivery statuses are forwarded", async () => {
  const payload = {
    object: "whatsapp_business_account",
    entry: [{ changes: [{ field: "messages", value: { metadata: { phone_number_id: PHONE_ID }, statuses: [{ id: "wamid.SENT1", status: "read", recipient_id: "5511988887777" }] } }] }]
  };
  const { body, signature } = signed(payload);
  await fetch(`${baseUrl}/webhooks/meta`, { method: "POST", headers: { "Content-Type": "application/json", "X-Hub-Signature-256": signature }, body });

  const status = await waitFor(() => events.find((item) => item.event.type === "message.status" && (item.event as { messageId: string }).messageId === "wamid.SENT1"));
  assert.equal((status.event as { status: string }).status, "read");
});

test("rejected credentials leave the session needing new configuration", async () => {
  graphFails = true;
  try {
    await call("PUT", "/v1/sessions/88/cloud", { phoneNumberId: "999", accessToken: "bad", appSecret: "s", verifyToken: "v" });
    await call("POST", "/v1/sessions/88/connect");
    const update = await waitFor(() => events.find((item) => item.event.type === "connection.update" && item.event.sessionId === "88" && item.event.status === "needs_qr"));
    assert.equal((update.event as { reason?: string }).reason, "cloud_credentials_rejected");
  } finally {
    graphFails = false;
  }
});

test("helpers normalize numbers, kinds and signatures", () => {
  assert.equal(digitsOf("+55 (11) 98888-7777@c.us"), "5511988887777");
  assert.equal(kindOfCloud({ type: "audio", audio: { voice: true } }), "voice");
  assert.equal(kindOfCloud({ type: "interactive" }), "text");
  assert.equal(textOf({ type: "interactive", interactive: { list_reply: { title: "Opção 2" } } }), "Opção 2");
  assert.match(textOf({ type: "location", location: { latitude: -23.5, longitude: -46.6, name: "Loja" } }), /\|Loja$/);
  const raw = Buffer.from("{}");
  assert.equal(verifySignature(raw, `sha256=${createHmac("sha256", "k").update(raw).digest("hex")}`, "k"), true);
  assert.equal(verifySignature(raw, undefined, "k"), false);
});
