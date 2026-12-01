import type { DatabaseSync } from "node:sqlite";
import type { CloudChannelConfig } from "../contract.ts";
import type { SecretStore } from "./secretStore.ts";

const SECRET_KEY = "cloud";

export class CloudChannelRepository {
  private readonly db: DatabaseSync;
  private readonly secrets: SecretStore;

  constructor(db: DatabaseSync, secrets: SecretStore) {
    this.db = db;
    this.secrets = secrets;
  }

  has(sessionId: string): boolean {
    return this.db.prepare("SELECT 1 FROM cloud_channels WHERE session_id = ?").get(sessionId) !== undefined;
  }

  get(sessionId: string): CloudChannelConfig | undefined {
    if (!this.has(sessionId)) {
      return undefined;
    }
    const raw = this.secrets.read(sessionId, SECRET_KEY);
    return raw ? (JSON.parse(raw) as CloudChannelConfig) : undefined;
  }

  sessionForPhoneNumber(phoneNumberId: string): string | undefined {
    const row = this.db.prepare("SELECT session_id FROM cloud_channels WHERE phone_number_id = ?").get(phoneNumberId) as { session_id: string } | undefined;
    return row?.session_id;
  }

  save(sessionId: string, config: CloudChannelConfig): void {
    this.secrets.transaction(() => {
      this.db.prepare("DELETE FROM cloud_channels WHERE phone_number_id = ? AND session_id <> ?").run(config.phoneNumberId, sessionId);
      this.db
        .prepare("INSERT INTO cloud_channels (session_id, phone_number_id) VALUES (?, ?) ON CONFLICT (session_id) DO UPDATE SET phone_number_id = excluded.phone_number_id")
        .run(sessionId, config.phoneNumberId);
      this.secrets.write(sessionId, SECRET_KEY, JSON.stringify(config));
    });
  }

  remove(sessionId: string): void {
    this.secrets.transaction(() => {
      this.db.prepare("DELETE FROM cloud_channels WHERE session_id = ?").run(sessionId);
      this.secrets.remove(sessionId, SECRET_KEY);
    });
  }

  acceptsVerifyToken(token: string): boolean {
    const sessions = this.db.prepare("SELECT session_id FROM cloud_channels").all() as { session_id: string }[];
    return sessions.some((row) => {
      const expected = this.get(row.session_id)?.verifyToken;
      return expected !== undefined && expected.length > 0 && expected === token;
    });
  }
}
