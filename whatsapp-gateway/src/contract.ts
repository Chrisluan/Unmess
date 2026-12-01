export const CONTRACT_VERSION = "v1";

export type SessionStatus = "disconnected" | "connecting" | "qr" | "connected" | "needs_qr";

export type MessageKind = "text" | "image" | "video" | "audio" | "voice" | "document" | "sticker" | "location" | "contact" | "unknown";

export type DeliveryStatus = "pending" | "sent" | "delivered" | "read" | "played" | "failed";

export interface MediaReference {
  ref: string;
  mimetype: string;
  filename?: string;
}

export interface Participant {
  jid: string;
  number: string;
  lid?: string;
  name: string;
  profilePicUrl?: string;
}

export interface InboundMessage {
  id: string;
  chatId: string;
  from: string;
  fromMe: boolean;
  fromApp: boolean;
  isGroup: boolean;
  pushName?: string;
  timestamp: number;
  kind: MessageKind;
  text?: string;
  media?: MediaReference;
  quotedMessageId?: string;
  sender: Participant;
  group?: Participant;
}

export type GatewayEvent =
  | { type: "message.received"; sessionId: string; message: InboundMessage }
  | { type: "message.status"; sessionId: string; messageId: string; chatId: string; status: DeliveryStatus }
  | { type: "connection.update"; sessionId: string; status: SessionStatus; phoneNumber?: string; reason?: string }
  | { type: "qr"; sessionId: string; qr: string };

export interface EventEnvelope {
  id: string;
  version: typeof CONTRACT_VERSION;
  occurredAt: string;
  event: GatewayEvent;
}

export interface TemplateSend {
  name: string;
  language: string;
  components?: unknown[];
}

export interface SendMessageCommand {
  to: string;
  text?: string;
  template?: TemplateSend;
  media?: MediaReference & { caption?: string; asVoice?: boolean; asDocument?: boolean; asSticker?: boolean };
  quotedMessageId?: string;
  quotedFromMe?: boolean;
}

export interface EditMessageCommand {
  chatId: string;
  text: string;
}

export interface DeleteMessageCommand {
  chatId: string;
  fromMe: boolean;
}

export interface ReadMessagesCommand {
  chatId: string;
  messageIds: string[];
}

export interface SessionSnapshot {
  sessionId: string;
  status: SessionStatus;
  phoneNumber?: string;
  qr?: string;
  lastError?: string;
  updatedAt: string;
}

export type ChannelType = "unmess" | "cloud";

export interface ChannelCapabilities {
  channelType: ChannelType;
  qrCode: boolean;
  editMessage: boolean;
  deleteMessage: boolean;
  templates: boolean;
  serviceWindow: boolean;
  groups: boolean;
  importContacts: boolean;
  profilePicture: boolean;
}

export interface CloudChannelConfig {
  phoneNumberId: string;
  businessAccountId?: string;
  accessToken: string;
  appSecret?: string;
  verifyToken?: string;
}

export interface MessageTemplate {
  name: string;
  language: string;
  status: string;
  category?: string;
  components?: unknown[];
}
