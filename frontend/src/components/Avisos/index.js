import React from "react";
import { ToastContainer } from "react-toastify";
import "react-toastify/dist/ReactToastify.css";
import GlobalStyles from "@mui/material/GlobalStyles";
import { useTheme } from "@mui/material/styles";

const Avisos = () => {
  const theme = useTheme();
  const c = theme.palette.unmess;

  const tipo = (cor) => ({
    background: c.superficie,
    color: c.texto,
    borderLeft: `4px solid ${cor}`
  });

  return (
    <>
      <GlobalStyles
        styles={{
          ".Toastify .Toastify__toast-container": {
            zIndex: 2000,
            width: 340,
            maxWidth: "calc(100vw - 24px)",
            padding: 0
          },
          ".Toastify .Toastify__toast": {
            minHeight: 0,
            borderRadius: `${theme.shape.borderRadius}px`,
            border: `1px solid ${c.linha}`,
            boxShadow: c.sombraFlutuante,
            padding: "10px 12px",
            marginBottom: 8,
            fontFamily: theme.typography.fontFamily,
            fontSize: "0.875rem",
            lineHeight: 1.4,
            alignItems: "center",
            background: c.superficie,
            color: c.texto
          },
          ".Toastify .Toastify__toast--default": tipo(c.linha),
          ".Toastify .Toastify__toast--dark": tipo(c.linha),
          ".Toastify .Toastify__toast--info": tipo(c.primaria),
          ".Toastify .Toastify__toast--success": tipo(c.sucesso),
          ".Toastify .Toastify__toast--warning": tipo(c.atencao),
          ".Toastify .Toastify__toast--error": tipo(c.erro),
          ".Toastify .Toastify__toast-body": {
            padding: 0,
            margin: 0,
            wordBreak: "break-word"
          },
          ".Toastify .Toastify__close-button": {
            color: c.textoApagado,
            opacity: 0.7,
            alignSelf: "center",
            marginLeft: 8
          },
          [theme.breakpoints.down("sm")]: {
            ".Toastify .Toastify__toast-container": {
              width: "calc(100vw - 24px)",
              left: 12,
              right: 12,
              bottom: 12,
              transform: "none",
              margin: 0
            },
            ".Toastify .Toastify__toast": {
              marginBottom: 8,
              borderRadius: `${theme.shape.borderRadius}px`
            }
          }
        }}
      />
      <ToastContainer
        position="bottom-right"
        autoClose={4000}
        limit={3}
        hideProgressBar
        closeOnClick
        pauseOnHover
        pauseOnFocusLoss={false}
        draggable={false}
      />
    </>
  );
};

export default Avisos;
