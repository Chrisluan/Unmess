import type { Server } from "node:http";
import type { DatabaseSync } from "node:sqlite";
import { BaileysAdapter } from "./adapters/baileysAdapter.ts";
import { CloudApiAdapter } from "./adapters/cloudApiAdapter.ts";
import { RoutingAdapter } from "./adapters/routingAdapter.ts";
import { FakeAdapter } from "./adapters/fakeAdapter.ts";
import type { WhatsappAdapter } from "./adapters/adapter.ts";
import type { GatewayConfig } from "./config.ts";
import { createApp } from "./http/app.ts";
import type { Logger } from "./logger.ts";
import { MediaStore } from "./media.ts";
import { Outbox } from "./outbox.ts";
import { PacedQueue } from "./sendQueue.ts";
import { SessionManager } from "./sessionManager.ts";
import { openDatabase } from "./storage/database.ts";
import { SecretStore } from "./storage/secretStore.ts";
import { SessionRepository } from "./storage/sessionRepository.ts";
import { CloudChannelRepository } from "./storage/cloudChannelRepository.ts";

export interface Gateway {
  app: ReturnType<typeof createApp>;
  db: DatabaseSync;
  sessions: SessionManager;
  outbox: Outbox;
  adapter: RoutingAdapter;
  channels: CloudChannelRepository;
  fake?: FakeAdapter;
  start(): Promise<Server>;
  stop(): Promise<void>;
}

export interface GatewayOverrides {
  databaseFile?: string;
  fake?: FakeAdapter;
  fetcher?: typeof fetch;
  graphFetcher?: typeof fetch;
}

export function createGateway(config: GatewayConfig, logger: Logger, overrides: GatewayOverrides = {}): Gateway {
  const db = openDatabase(config.dataDir, overrides.databaseFile);
  const outbox = new Outbox(
    db,
    {
      webhookUrl: config.coreWebhookUrl,
      secret: config.webhookSecret,
      pollMs: config.outboxPollMs,
      maxBackoffMs: config.outboxMaxBackoffMs
    },
    logger,
    overrides.fetcher
  );

  const secrets = new SecretStore(db, config.encryptionKey);
  const media = new MediaStore(config.mediaDir);
  const fake = config.mode === "fake" ? (overrides.fake ?? new FakeAdapter()) : undefined;
  const unmess: WhatsappAdapter = fake ?? new BaileysAdapter(secrets, media, logger, { syncFullHistory: config.syncFullHistory });
  const channels = new CloudChannelRepository(db, secrets);
  const cloud = new CloudApiAdapter(channels, media, logger, { graphUrl: config.metaGraphUrl, fetcher: overrides.graphFetcher });
  const adapter = new RoutingAdapter(unmess, cloud, channels);

  const sessions = new SessionManager(adapter, new SessionRepository(db), outbox, new PacedQueue(config.sendIntervalMs), logger);
  const app = createApp({ apiToken: config.apiToken, mode: config.mode, db, sessions, outbox, logger, fake, adapter, channels });
  let server: Server | undefined;

  return {
    app,
    db,
    sessions,
    outbox,
    adapter,
    channels,
    fake,
    async start() {
      outbox.start();
      await sessions.resume();
      server = await new Promise<Server>((resolve) => {
        const listening = app.listen(config.port, () => resolve(listening));
      });
      return server;
    },
    async stop() {
      if (server) {
        await new Promise<void>((resolve) => server?.close(() => resolve()));
      }
      await sessions.stop();
      await outbox.stop();
      db.close();
    }
  };
}
