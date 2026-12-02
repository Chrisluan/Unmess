import api from "./api";

let renovando = null;

export const lerToken = () => {
  try {
    return JSON.parse(localStorage.getItem("token"));
  } catch {
    return null;
  }
};

export const tokenVencido = (token, folgaMs = 30000) => {
  try {
    const corpo = token.split(".")[1].replace(/-/g, "+").replace(/_/g, "/");
    return JSON.parse(atob(corpo)).exp * 1000 - folgaMs <= Date.now();
  } catch {
    return false;
  }
};

export const renovarSessao = () => {
  if (!renovando) {
    renovando = api
      .post("/auth/refresh_token")
      .then(({ data }) => {
        if (data?.token) {
          localStorage.setItem("token", JSON.stringify(data.token));
          api.defaults.headers.Authorization = `Bearer ${data.token}`;
        }
      })
      .finally(() => {
        renovando = null;
      });
  }
  return renovando;
};
