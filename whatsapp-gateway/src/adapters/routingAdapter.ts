import type { ChannelCapabilities, DeleteMessageCommand, EditMessageCommand, ReadMessagesCommand, SendMessageCommand } from "../contract.ts";
import type { CloudChannelRepository } from "../storage/cloudChannelRepository.ts";
import type { AdapterListener, NumberCheck, PhoneContact, WhatsappAdapter } from "./adapter.ts";
import type { CloudApiAdapter } from "./cloudApiAdapter.ts";

export const UNMESS_CAPABILITIES: ChannelCapabilities = {
  channelType: "unmess",
  qrCode: true,
  editMessage: true,
  deleteMessage: true,
  templates: false,
  serviceWindow: false,
  groups: true,
  importContacts: true,
  profilePicture: true
};

export const CLOUD_CAPABILITIES: ChannelCapabilities = {
  channelType: "cloud",
  qrCode: false,
  editMessage: false,
  deleteMessage: false,
  templates: true,
  serviceWindow: true,
  groups: false,
  importContacts: false,
  profilePicture: false
};

export class RoutingAdapter implements WhatsappAdapter {
  private readonly unmess: WhatsappAdapter;
  readonly cloud: CloudApiAdapter;
  private readonly channels: CloudChannelRepository;

  constructor(unmess: WhatsappAdapter, cloud: CloudApiAdapter, channels: CloudChannelRepository) {
    this.unmess = unmess;
    this.cloud = cloud;
    this.channels = channels;
  }

  capabilities(sessionId: string): ChannelCapabilities {
    return this.channels.has(sessionId) ? CLOUD_CAPABILITIES : UNMESS_CAPABILITIES;
  }

  connect(sessionId: string, listener: AdapterListener): Promise<void> {
    return this.pick(sessionId).connect(sessionId, listener);
  }

  disconnect(sessionId: string, logout: boolean): Promise<void> {
    return this.pick(sessionId).disconnect(sessionId, logout);
  }

  send(sessionId: string, command: SendMessageCommand): Promise<{ messageId: string; chatId: string }> {
    return this.pick(sessionId).send(sessionId, command);
  }

  editMessage(sessionId: string, messageId: string, command: EditMessageCommand): Promise<void> {
    return this.pick(sessionId).editMessage(sessionId, messageId, command);
  }

  deleteMessage(sessionId: string, messageId: string, command: DeleteMessageCommand): Promise<void> {
    return this.pick(sessionId).deleteMessage(sessionId, messageId, command);
  }

  markRead(sessionId: string, command: ReadMessagesCommand): Promise<void> {
    return this.pick(sessionId).markRead(sessionId, command);
  }

  checkNumber(sessionId: string, number: string): Promise<NumberCheck> {
    return this.pick(sessionId).checkNumber(sessionId, number);
  }

  profilePictureUrl(sessionId: string, jid: string): Promise<string | undefined> {
    return this.pick(sessionId).profilePictureUrl(sessionId, jid);
  }

  contacts(sessionId: string): Promise<PhoneContact[]> {
    return this.pick(sessionId).contacts(sessionId);
  }

  async shutdown(): Promise<void> {
    await Promise.all([this.unmess.shutdown(), this.cloud.shutdown()]);
  }

  private pick(sessionId: string): WhatsappAdapter {
    return this.channels.has(sessionId) ? this.cloud : this.unmess;
  }
}
