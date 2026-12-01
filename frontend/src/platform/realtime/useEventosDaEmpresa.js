import { useEffect, useRef } from "react";

import openSocket from "../../services/socket-io";

let compartilhado = null;
let usuarios = 0;

const obter = () => {
	if (!compartilhado) compartilhado = openSocket();
	usuarios += 1;
	return compartilhado;
};

const liberar = () => {
	usuarios -= 1;
	if (usuarios <= 0 && compartilhado) {
		compartilhado.disconnect();
		compartilhado = null;
		usuarios = 0;
	}
};

export const useEventosDaEmpresa = (eventos, aoReceber, atrasoMs = 400) => {
	const callback = useRef(aoReceber);
	callback.current = aoReceber;
	const chave = (eventos || []).join("|");

	useEffect(() => {
		const lista = chave ? chave.split("|") : [];
		if (lista.length === 0) return undefined;

		const socket = obter();
		let temporizador = null;
		const disparar = (dados) => {
			clearTimeout(temporizador);
			temporizador = setTimeout(() => callback.current(dados), atrasoMs);
		};
		lista.forEach((evento) => socket.on(evento, disparar));

		return () => {
			clearTimeout(temporizador);
			lista.forEach((evento) => socket.off(evento, disparar));
			liberar();
		};
	}, [chave, atrasoMs]);
};
