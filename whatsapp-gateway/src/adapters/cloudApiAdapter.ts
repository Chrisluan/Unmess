import { createHmac, timingSafeEqual } from "node:crypto";
import type { CloudChannelConfig, DeleteMessageCommand, EditMessageCommand, InboundMessage, MessageKind, MessageTemplate, ReadMessagesCommand, SendMessageCommand } from "../contract.ts";
import type { Logger } from "../logger.ts";
import type { MediaStore } from "../media.ts";
import type { CloudChannelRepository } from "../storage/cloudChannelRepository.ts";
import { NotSupportedByChannelError, SessionUnavailableError, type AdapterListener, type NumberCheck, type PhoneContact, type WhatsappAdapter } from "./adapter.ts";

export interface CloudApiOptions {
  graphUrl: string;
  fetcher?: typeof fetch;
}

interface CloudContact {
  wa_id?: string;
  profile?: { name?: string };
}

interface CloudMedia {
  id?: string;
  mime_type?: string;
  caption?: string;
  filename?: string;
  voice?: boolean;
}

interface CloudMessage {
  from?: string;
  id?: string;
  timestamp?: string;
  type?: string;
  text?: { body?: string };
  image?: CloudMedia;
  video?: CloudMedia;
  audio?: CloudMedia;
  document?: CloudMedia;
  sticker?: CloudMedia;
  location?: { latitude?: number; longitude?: number; name?: string; address?: string };
  contacts?: { name?: { formatted_name?: string }; phones?: { phone?: string; wa_id?: string }[] }[];
  button?: { text?: string };
  interactive?: { button_reply?: { title?: string }; list_reply?: { title?: string } };
  context?: { id?: string };
}

interface CloudStatus {
  id?: string;
  status?: string;
  recipient_id?: string;
}

interface CloudValue {
  metadata?: { phone_number_id?: string; display_phone_number?: string };
  contacts?: CloudContact[];
  messages?: CloudMessage[];
  statuses?: CloudStatus[];
}

export interface CloudWebhookPayload {
  object?: string;
  entry?: { changes?: { field?: string; value?: CloudValue }[] }[];
}

const MEDIA_KINDS: Record<string, MessageKind> = {
  image: "image",
  video: "video",
  audio: "audio",
  document: "document",
  sticker: "sticker"
};

const STATUS_MAP: Record<string, "sent" | "delivered" | "read" | "failed"> = {
  sent: "sent",
  delivered: "delivered",
  read: "read",
  failed: "failed"
};

export function digitsOf(value: string): string {
  return value.split("@")[0]!.split(":")[0]!.replace(/\D/g, "");
}

export function jidOf(number: string): string {
  return `${digitsOf(number)}@s.whatsapp.net`;
}

export function verifySignature(rawBody: Buffer, header: string | undefined, appSecret: string): boolean {
  if (!header?.startsWith("sha256=")) {
    return false;
  }
  const expected = Buffer.from(createHmac("sha256", appSecret).update(rawBody).digest("hex"), "utf8");
  const received = Buffer.from(header.slice(7), "utf8");
  return expected.length === received.length && timingSafeEqual(expected, received);
}

export function phoneNumberIdsOf(payload: CloudWebhookPayload): string[] {
  const ids = new Set<string>();
  for (const entry of payload.entry ?? []) {
    for (const change of entry.changes ?? []) {
      const id = change.value?.metadata?.phone_number_id;
      if (id) {
        ids.add(id);
      }
    }
  }
  return [...ids];
}

export function textOf(message: CloudMessage): string {
  switch (message.type) {
    case "text":
      return message.text?.body ?? "";
    case "image":
    case "video":
    case "document":
      return message[message.type]?.caption ?? "";
    case "button":
      return message.button?.text ?? "";
    case "interactive":
      return message.interactive?.button_reply?.title ?? message.interactive?.list_reply?.title ?? "";
    case "location": {
      const location = message.location;
      if (!location) {
        return "";
      }
      const maps = `https://maps.google.com/maps?q=${location.latitude}%2C${location.longitude}&z=17&hl=pt-BR`;
      return `${maps}|${location.name || location.address || `${location.latitude}, ${location.longitude}`}`;
    }
    case "contacts":
      return (message.contacts ?? [])
        .map((contact) => {
          const phone = contact.phones?.[0];
          const name = contact.name?.formatted_name ?? "";
          return `BEGIN:VCARD\nVERSION:3.0\nFN:${name}\nTEL;type=CELL;waid=${phone?.wa_id ?? ""}:${phone?.phone ?? ""}\nEND:VCARD`;
        })
        .join("\n");
    default:
      return "";
  }
}

export function kindOfCloud(message: CloudMessage): MessageKind {
  if (message.type === "audio") {
    return message.audio?.voice ? "voice" : "audio";
  }
  if (message.type && MEDIA_KINDS[message.type]) {
    return MEDIA_KINDS[message.type]!;
  }
  switch (message.type) {
    case "text":
    case "button":
    case "interactive":
      return "text";
    case "location":
      return "location";
    case "contacts":
      return "contact";
    default:
      return "unknown";
  }
}

export class CloudApiAdapter implements WhatsappAdapter {
  private readonly channels: CloudChannelRepository;
  private readonly media: MediaStore;
  private readonly logger: Logger;
  private readonly graphUrl: string;
  private readonly fetcher: typeof fetch;
  private readonly listeners = new Map<string, AdapterListener>();

  constructor(channels: CloudChannelRepository, media: MediaStore, logger: Logger, options: CloudApiOptions) {
    this.channels = channels;
    this.media = media;
    this.logger = logger;
    this.graphUrl = options.graphUrl;
    this.fetcher = options.fetcher ?? fetch;
  }

  async connect(sessionId: string, listener: AdapterListener): Promise<void> {
    this.listeners.set(sessionId, listener);
    listener.onConnection(sessionId, { state: "connecting" });
    const config = this.channels.get(sessionId);
    if (!config) {
      listener.onConnection(sessionId, { state: "closed", reason: "cloud_not_configured", loggedOut: true });
      return;
    }

    try {
      const info = await this.graph<{ display_phone_number?: string }>(config, "GET", `/${config.phoneNumberId}?fields=display_phone_number,verified_name`);
      listener.onConnection(sessionId, { state: "open", phoneNumber: info.display_phone_number ? digitsOf(info.display_phone_number) : undefined });
    } catch (error) {
      this.logger.warn({ err: error, sessionId }, "cloud api credentials rejected");
      listener.onConnection(sessionId, { state: "closed", reason: "cloud_credentials_rejected", loggedOut: true });
    }
  }

  async disconnect(sessionId: string, _logout: boolean): Promise<void> {
    const listener = this.listeners.get(sessionId);
    this.listeners.delete(sessionId);
    listener?.onConnection(sessionId, { state: "closed", reason: "disconnected", loggedOut: false });
  }

  async send(sessionId: string, command: SendMessageCommand): Promise<{ messageId: string; chatId: string }> {
    const config = this.configFor(sessionId);
    const to = digitsOf(command.to);
    const body: Record<string, unknown> = { messaging_product: "whatsapp", recipient_type: "individual", to };
    if (command.quotedMessageId) {
      body.context = { message_id: command.quotedMessageId };
    }

    if (command.template) {
      body.type = "template";
      body.template = {
        name: command.template.name,
        language: { code: command.template.language },
        ...(command.template.components?.length ? { components: command.template.components } : {})
      };
    } else if (command.media) {
      const mediaId = await this.upload(config, command.media.ref, command.media.mimetype, command.media.filename);
      const type = command.media.asSticker
        ? "sticker"
        : command.media.asDocument
          ? "document"
          : command.media.mimetype.startsWith("image/")
            ? "image"
            : command.media.mimetype.startsWith("video/")
              ? "video"
              : command.media.mimetype.startsWith("audio/")
                ? "audio"
                : "document";
      const payload: Record<string, unknown> = { id: mediaId };
      if (command.media.caption && (type === "image" || type === "video" || type === "document")) {
        payload.caption = command.media.caption;
      }
      if (type === "document" && command.media.filename) {
        payload.filename = command.media.filename;
      }
      body.type = type;
      body[type] = payload;
    } else {
      body.type = "text";
      body.text = { body: command.text ?? "", preview_url: false };
    }

    const result = await this.graph<{ messages?: { id?: string }[] }>(config, "POST", `/${config.phoneNumberId}/messages`, body);
    const messageId = result.messages?.[0]?.id;
    if (!messageId) {
      throw new Error("Cloud API did not return a message id");
    }
    return { messageId, chatId: jidOf(to) };
  }

  async editMessage(_sessionId: string, _messageId: string, _command: EditMessageCommand): Promise<void> {
    throw new NotSupportedByChannelError("the official API does not edit messages");
  }

  async deleteMessage(_sessionId: string, _messageId: string, _command: DeleteMessageCommand): Promise<void> {
    throw new NotSupportedByChannelError("the official API does not delete messages");
  }

  async markRead(sessionId: string, command: ReadMessagesCommand): Promise<void> {
    const config = this.configFor(sessionId);
    const last = command.messageIds[0];
    if (last) {
      await this.graph(config, "POST", `/${config.phoneNumberId}/messages`, { messaging_product: "whatsapp", status: "read", message_id: last });
    }
  }

  async checkNumber(_sessionId: string, number: string): Promise<NumberCheck> {
    const digits = digitsOf(number);
    return digits.length >= 8 ? { exists: true, jid: jidOf(digits) } : { exists: false };
  }

  async profilePictureUrl(_sessionId: string, _jid: string): Promise<string | undefined> {
    return undefined;
  }

  async contacts(_sessionId: string): Promise<PhoneContact[]> {
    return [];
  }

  async shutdown(): Promise<void> {
    this.listeners.clear();
  }

  async templates(sessionId: string): Promise<MessageTemplate[]> {
    const config = this.channels.get(sessionId);
    if (!config) {
      throw new SessionUnavailableError(`cloud session ${sessionId} is not configured`);
    }
    if (!config.businessAccountId) {
      return [];
    }
    const result = await this.graph<{ data?: MessageTemplate[] }>(
      config,
      "GET",
      `/${config.businessAccountId}/message_templates?fields=name,language,status,category,components&limit=200`
    );
    return (result.data ?? []).map((template) => ({
      name: template.name,
      language: template.language,
      status: template.status,
      category: template.category,
      components: template.components
    }));
  }

  async handleWebhook(payload: CloudWebhookPayload): Promise<void> {
    for (const entry of payload.entry ?? []) {
      for (const change of entry.changes ?? []) {
        const value = change.value;
        const phoneNumberId = value?.metadata?.phone_number_id;
        const sessionId = phoneNumberId ? this.channels.sessionForPhoneNumber(phoneNumberId) : undefined;
        if (!value || !sessionId) {
          continue;
        }
        const listener = this.listeners.get(sessionId);
        if (!listener) {
          this.logger.warn({ sessionId }, "cloud webhook for a session that is not connected");
          continue;
        }

        for (const status of value.statuses ?? []) {
          const mapped = status.status ? STATUS_MAP[status.status] : undefined;
          if (status.id && mapped) {
            listener.onStatus(sessionId, status.id, jidOf(status.recipient_id ?? ""), mapped);
          }
        }

        for (const message of value.messages ?? []) {
          const inbound = await this.normalize(sessionId, message, value.contacts ?? []);
          if (inbound) {
            listener.onMessage(sessionId, inbound);
          }
        }
      }
    }
  }

  appSecretFor(phoneNumberId: string): string | undefined {
    const sessionId = this.channels.sessionForPhoneNumber(phoneNumberId);
    return sessionId ? this.channels.get(sessionId)?.appSecret : undefined;
  }

  private async normalize(sessionId: string, message: CloudMessage, contacts: CloudContact[]): Promise<InboundMessage | undefined> {
    if (!message.id || !message.from || message.type === "reaction" || message.type === "system" || message.type === "unsupported") {
      return undefined;
    }

    const number = digitsOf(message.from);
    const jid = jidOf(number);
    const name = contacts.find((contact) => contact.wa_id === message.from)?.profile?.name?.trim() || undefined;
    const kind = kindOfCloud(message);

    let media: InboundMessage["media"];
    const mediaContent = message.type ? (message as Record<string, unknown>)[message.type] as CloudMedia | undefined : undefined;
    if (MEDIA_KINDS[message.type ?? ""] && mediaContent?.id) {
      try {
        media = await this.download(sessionId, message.id, mediaContent);
      } catch (error) {
        this.logger.error({ err: error, messageId: message.id }, "error downloading cloud media");
      }
    }

    return {
      id: message.id,
      chatId: jid,
      from: jid,
      fromMe: false,
      fromApp: false,
      isGroup: false,
      pushName: name,
      timestamp: Number(message.timestamp ?? Math.floor(Date.now() / 1000)),
      kind,
      text: textOf(message),
      media,
      quotedMessageId: message.context?.id,
      sender: { jid, number, name: name ?? number }
    };
  }

  private async download(sessionId: string, messageId: string, content: CloudMedia): Promise<InboundMessage["media"]> {
    const config = this.configFor(sessionId);
    const info = await this.graph<{ url?: string; mime_type?: string }>(config, "GET", `/${content.id}`);
    if (!info.url) {
      return undefined;
    }
    const response = await this.fetcher(info.url, { headers: { Authorization: `Bearer ${config.accessToken}` } });
    if (!response.ok) {
      throw new Error(`media download failed with ${response.status}`);
    }
    const mimetype = content.mime_type ?? info.mime_type ?? "application/octet-stream";
    const data = Buffer.from(await response.arrayBuffer());
    const filename = content.filename;
    return { ref: await this.media.save(sessionId, messageId, mimetype.split(";")[0] ?? mimetype, data, filename), mimetype, filename };
  }

  private async upload(config: CloudChannelConfig, ref: string, mimetype: string, filename?: string): Promise<string> {
    const data = await this.media.read(ref);
    const form = new FormData();
    form.append("messaging_product", "whatsapp");
    form.append("type", mimetype);
    form.append("file", new Blob([new Uint8Array(data)], { type: mimetype }), filename ?? ref.split("/").pop() ?? "file");
    const result = await this.graph<{ id?: string }>(config, "POST", `/${config.phoneNumberId}/media`, form);
    if (!result.id) {
      throw new Error("Cloud API did not return a media id");
    }
    return result.id;
  }

  private configFor(sessionId: string): CloudChannelConfig {
    const config = this.channels.get(sessionId);
    if (!config || !this.listeners.has(sessionId)) {
      throw new SessionUnavailableError(`cloud session ${sessionId} is not connected`);
    }
    return config;
  }

  private async graph<T>(config: CloudChannelConfig, method: string, path: string, body?: unknown): Promise<T> {
    const headers: Record<string, string> = { Authorization: `Bearer ${config.accessToken}` };
    let payload: BodyInit | undefined;
    if (body instanceof FormData) {
      payload = body;
    } else if (body !== undefined) {
      headers["Content-Type"] = "application/json";
      payload = JSON.stringify(body);
    }

    const response = await this.fetcher(`${this.graphUrl}${path}`, { method, headers, body: payload });
    const text = await response.text();
    if (!response.ok) {
      throw new Error(`graph ${method} ${path.split("?")[0]} failed with ${response.status}: ${text.slice(0, 300)}`);
    }
    return (text ? JSON.parse(text) : {}) as T;
  }
}
