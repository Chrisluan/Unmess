import { useContext, useEffect, useState } from "react";

import api from "../../services/api";
import { AuthContext } from "../../context/Auth/AuthContext";

// A definição das abas é estática e várias listas montam ao mesmo tempo.
// A promessa é guardada no módulo para todas compartilharem uma única
// requisição, em vez de uma por lista.
let cache = null;
let cacheDoUsuario = null;

const fetchRules = userId => {
  if (!cache || cacheDoUsuario !== userId) {
    cacheDoUsuario = userId;
    cache = api
      .get("/tickets/tab-rules")
      .then(({ data }) => {
        const { visibilidade = null, ...rules } = data || {};
        return { rules, visibilidade };
      })
      .catch(err => {
        // Não fixa a falha no cache: a próxima montagem tenta de novo.
        cache = null;
        throw err;
      });
  }
  return cache;
};

/**
 * Regras das abas do painel, definidas no backend. Enquanto `loaded` for
 * falso o chamador não deve decidir nada sobre pertencimento de ticket — sem
 * a regra, aceitar ou rejeitar seria adivinhação.
 */
const useTicketTabRules = () => {
  const { user } = useContext(AuthContext);
  const userId = user?.id;
  const [estado, setEstado] = useState(null);

  useEffect(() => {
    let ativo = true;

    if (!userId) {
      setEstado(null);
      return undefined;
    }

    fetchRules(userId)
      .then(data => {
        if (ativo) setEstado(data);
      })
      .catch(() => {
        if (ativo) setEstado(null);
      });

    return () => {
      ativo = false;
    };
  }, [userId]);

  return {
    rules: estado?.rules ?? null,
    visibilidade: estado?.visibilidade ?? null,
    loaded: estado !== null,
  };
};

export default useTicketTabRules;
