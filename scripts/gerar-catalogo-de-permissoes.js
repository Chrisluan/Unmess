#!/usr/bin/env node
const fs = require("fs");
const path = require("path");

const raiz = path.join(__dirname, "..");
const dist = path.join(raiz, "backend", "dist", "helpers", "permissions");

if (!fs.existsSync(path.join(dist, "catalog.js"))) {
  console.error("Rode antes: npm --prefix backend run build");
  process.exit(1);
}

const catalogo = require(path.join(dist, "catalog.js"));
const modelos = require(path.join(dist, "roleTemplates.js"));

const saida = {
  modules: catalogo.MODULES,
  levels: catalogo.NIVEIS,
  scopes: catalogo.ESCOPOS,
  templates: modelos.MODELOS_DE_CARGO,
  renamed: catalogo.PERMISSOES_RENOMEADAS,
  all: catalogo.ALL_PERMISSIONS,
  adminSlug: modelos.SLUG_ADMINISTRADOR
};

const destino = path.join(raiz, "backend-dotnet", "src", "Unmess.Application", "Permissoes", "catalogo-de-permissoes.json");
fs.writeFileSync(destino, JSON.stringify(saida, null, 2) + "\n");
console.log(`${saida.all.length} permissões em ${Object.keys(saida.modules).length} módulos -> ${path.relative(raiz, destino)}`);
