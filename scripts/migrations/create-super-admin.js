const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const { parseEnv } = require("util");
const bcrypt = require("bcryptjs");
const mysql = require("mysql2/promise");

const args = process.argv.slice(2);
const reset = args.includes("--reset");
const email = (args.find(arg => !arg.startsWith("--")) || "").trim().toLowerCase();
const envFile = path.resolve(__dirname, "../../../../shared/.env");

async function main() {
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
    throw new Error("Uso: node create-super-admin.js <e-mail> [--reset]");
  }
  const env = fs.existsSync(envFile) ? parseEnv(fs.readFileSync(envFile, "utf8")) : process.env;
  const db = await mysql.createConnection({
    host: env.DB_HOST,
    port: Number(env.DB_PORT) || 3306,
    user: env.DB_USER,
    password: env.DB_PASS,
    database: env.DB_NAME
  });
  try {
    const [[existing]] = await db.execute("SELECT id, profile FROM Users WHERE email = ?", [email]);
    if (existing && existing.profile !== "super") throw new Error("Esse e-mail já é de um usuário comum.");
    if (existing && !reset) throw new Error("Esse super admin já existe. Use --reset para gerar outra senha.");
    if (!existing && reset) throw new Error("Esse super admin não existe.");

    const password = crypto.randomBytes(15).toString("base64url");
    const hash = await bcrypt.hash(password, 12);
    if (existing) {
      await db.execute("UPDATE Users SET passwordHash = ?, tokenVersion = tokenVersion + 1, updatedAt = UTC_TIMESTAMP() WHERE id = ?", [hash, existing.id]);
    } else {
      await db.execute(
        "INSERT INTO Users (name, email, passwordHash, profile, companyId, tokenVersion, createdAt, updatedAt) VALUES (?, ?, ?, 'super', NULL, 0, UTC_TIMESTAMP(), UTC_TIMESTAMP())",
        ["Super Admin", email, hash]
      );
    }
    console.log(`Banco: ${env.DB_NAME}`);
    console.log(`E-mail: ${email}`);
    console.log(`Senha: ${password}`);
  } finally {
    await db.end();
  }
}

main().catch(error => {
  console.error(error.message);
  process.exit(1);
});
