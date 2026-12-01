import React, { useState } from "react";

import makeStyles from "@mui/styles/makeStyles";
import Button from "@mui/material/Button";
import ButtonGroup from "@mui/material/ButtonGroup";
import Menu from "@mui/material/Menu";
import MenuItem from "@mui/material/MenuItem";
import ListItemText from "@mui/material/ListItemText";
import Divider from "@mui/material/Divider";
import Checkbox from "@mui/material/Checkbox";
import Tooltip from "@mui/material/Tooltip";
import Chip from "@mui/material/Chip";
import DashboardCustomizeOutlinedIcon from "@mui/icons-material/DashboardCustomizeOutlined";
import AddIcon from "@mui/icons-material/Add";
import ArrowDropDownIcon from "@mui/icons-material/ArrowDropDown";
import LockOutlinedIcon from "@mui/icons-material/LockOutlined";

const useStyles = makeStyles({
	barra: { display: "flex", alignItems: "center", gap: 8, flexWrap: "wrap", justifyContent: "flex-end" },
});

const ORIGENS = {
	user: "Sua tela",
	role: "Tela do cargo",
	company: "Tela da empresa",
	segment: "Padrão do ramo",
	default: "Padrão",
};

const BarraDePersonalizacao = ({ edicao, compacta = false }) => {
	const classes = useStyles();
	const [ancora, setAncora] = useState(null);
	const [travar, setTravar] = useState(false);
	const { layout } = edicao;

	if (!layout) return null;

	if (!edicao.editando) {
		return (
			<div className={classes.barra}>
				{!compacta && <Chip size="small" variant="outlined" label={ORIGENS[layout.source] || layout.source} />}
				{layout.locked && (
					<Tooltip title="Quem administra a empresa travou esta tela">
						<LockOutlinedIcon fontSize="small" color="action" />
					</Tooltip>
				)}
				{edicao.podeEditar && (
					<Button size="small" variant="outlined" startIcon={<DashboardCustomizeOutlinedIcon />} onClick={edicao.comecar}>
						{compacta ? "Personalizar" : "Personalizar tela"}
					</Button>
				)}
			</div>
		);
	}

	const salvarComo = (scope) => {
		setAncora(null);
		edicao.concluir({ scope, roleId: scope === "role" ? layout.roleId : null, locked: scope !== "user" && travar });
	};

	return (
		<div className={classes.barra}>
			<Button size="small" startIcon={<AddIcon />} onClick={edicao.abrirGaleria}>
				Widget
			</Button>
			<Button size="small" onClick={edicao.cancelar} disabled={edicao.salvando}>
				Cancelar
			</Button>
			{layout.source === "user" && (
				<Button size="small" onClick={edicao.voltarAoPadrao} disabled={edicao.salvando}>
					Voltar ao padrão
				</Button>
			)}
			{edicao.podeGerenciar ? (
				<>
					<ButtonGroup size="small" variant="contained" disabled={edicao.salvando}>
						<Button onClick={() => salvarComo("user")}>Salvar</Button>
						<Button aria-label="Mais opções de salvamento" onClick={(e) => setAncora(e.currentTarget)}>
							<ArrowDropDownIcon />
						</Button>
					</ButtonGroup>
					<Menu anchorEl={ancora} open={!!ancora} onClose={() => setAncora(null)}>
						<MenuItem onClick={() => salvarComo("user")}>
							<ListItemText primary="Só para mim" />
						</MenuItem>
						{layout.roleId && (
							<MenuItem onClick={() => salvarComo("role")}>
								<ListItemText primary="Para o meu cargo" secondary="Todos com o mesmo cargo veem esta tela" />
							</MenuItem>
						)}
						<MenuItem onClick={() => salvarComo("company")}>
							<ListItemText primary="Para toda a empresa" secondary="Vira o padrão de quem não personalizou" />
						</MenuItem>
						<Divider />
						<MenuItem onClick={() => setTravar((valor) => !valor)}>
							<Checkbox size="small" checked={travar} sx={{ p: 0, mr: 1 }} />
							<ListItemText primary="Travar para a equipe" secondary="Ninguém altera a tela do cargo ou da empresa" />
						</MenuItem>
					</Menu>
				</>
			) : (
				<Button size="small" variant="contained" onClick={() => salvarComo("user")} disabled={edicao.salvando}>
					Salvar
				</Button>
			)}
		</div>
	);
};

export default BarraDePersonalizacao;
