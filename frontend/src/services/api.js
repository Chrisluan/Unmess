import axios from "axios";
import { getBackendUrl, getPlatformUrl } from "../config";

export const ROTAS_DA_PLATAFORMA = [
	/^\/modules(\/|$|\?)/,
	/^\/segments(\/|$|\?)/,
	/^\/layouts(\/|$|\?)/,
	/^\/metrics(\/|$|\?)/,
	/^\/vehicles(\/|$|\?)/,
	/^\/vehicle-interests(\/|$|\?)/,
	/^\/channels(\/|$|\?)/,
	/^\/whatsapp\/\d+\/templates(\/|$|\?)/,
	/^\/tickets\/\d+\/window(\/|$|\?)/,
	/^\/messages\/\d+\/template(\/|$|\?)/,
];

export const ehRotaDaPlataforma = (url = "") => ROTAS_DA_PLATAFORMA.some((rota) => rota.test(url));

const api = axios.create({
	baseURL: getBackendUrl(),
	withCredentials: true,
});

api.interceptors.request.use((config) => {
	if ((!config.baseURL || config.baseURL === getBackendUrl()) && ehRotaDaPlataforma(config.url)) {
		config.baseURL = getPlatformUrl();
	}
	return config;
});

export default api;
