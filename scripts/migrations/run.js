const fs = require("fs");
const path = require("path");
const { spawnSync } = require("child_process");
const ts = require("typescript");

const missing = ["DB_HOST", "DB_NAME", "DB_USER", "DB_PASS"].filter(key => !process.env[key]);
if (missing.length > 0) {
  console.error(`Missing environment variables: ${missing.join(", ")}`);
  process.exit(1);
}

const source = path.resolve(__dirname, "../../backend/src");
const output = path.join(__dirname, "dist");
fs.rmSync(output, { recursive: true, force: true });

for (const folder of ["database/migrations", "helpers/permissions"]) {
  fs.mkdirSync(path.join(output, folder), { recursive: true });
  for (const file of fs.readdirSync(path.join(source, folder))) {
    if (!file.endsWith(".ts")) continue;
    const { outputText } = ts.transpileModule(fs.readFileSync(path.join(source, folder, file), "utf8"), {
      compilerOptions: { target: "ES2017", module: "CommonJS", esModuleInterop: true }
    });
    fs.writeFileSync(path.join(output, folder, file.replace(/\.ts$/, ".js")), outputText);
  }
}

const cli = path.join(__dirname, "node_modules/sequelize-cli/lib/sequelize");
const result = spawnSync(
  process.execPath,
  [cli, "db:migrate", "--config", path.join(__dirname, "config.js"), "--migrations-path", path.join(output, "database/migrations")],
  { cwd: __dirname, stdio: "inherit" }
);
process.exit(result.status ?? 1);
