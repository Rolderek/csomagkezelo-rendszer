import { StrictMode } from "react";
import { CssBaseline } from "@mui/material";
import { createTheme, ThemeProvider } from "@mui/material/styles";
import { createRoot } from "react-dom/client";
import { createBrowserRouter } from "react-router";
import { RouterProvider } from "react-router/dom";
import "./index.css";
import Layout from "./pages/Layout.jsx";
import { allPages } from "./pages/pages.js";
import AuthProvider from "./provider/AuthProvider";

const theme = createTheme({
  palette: {
    primary: { main: "#62276f", contrastText: "#fff6fc" },
    secondary: { main: "#a91960", contrastText: "#fff6fc" },
    background: { default: "#eee3f1", paper: "#faf0f7" },
    text: { primary: "#2e1639", secondary: "#5d4266" },
    divider: "#d8bedb",
  },
  shape: { borderRadius: 10 },
  typography: {
    fontFamily: '"Segoe UI", system-ui, sans-serif',
    h4: { fontWeight: 700 },
    h5: { fontWeight: 700 },
    h6: { fontWeight: 700 },
    button: { textTransform: "none", fontWeight: 600 },
  },
  components: {
    MuiButton: { defaultProps: { disableElevation: true } },
    MuiTab: { styleOverrides: { root: { textTransform: "none", fontWeight: 600 } } },
    MuiTabs: {
      defaultProps: { allowScrollButtonsMobile: true },
      styleOverrides: { scrollButtons: { width: 32 } },
    },
    MuiOutlinedInput: {
      styleOverrides: {
        root: {
          backgroundColor: "#fcf4fa",
          "& .MuiOutlinedInput-notchedOutline": { borderColor: "#987896" },
        },
      },
    },
    MuiTableContainer: {
      styleOverrides: {
        root: { border: "1px solid #d8bedb", borderRadius: 10 },
      },
    },
    MuiTable: { styleOverrides: { root: { backgroundColor: "#faf0f7" } } },
    MuiTableHead: { styleOverrides: { root: { backgroundColor: "#e7d4ee" } } },
    MuiTableBody: {
      styleOverrides: { root: { "& .MuiTableRow-root:nth-of-type(even)": { backgroundColor: "#f2e5f1" } } },
    },
    MuiTableCell: { styleOverrides: { head: { fontWeight: 700 }, root: { borderBottomColor: "#dfcae1" } } },
  },
});

const router = createBrowserRouter([
  {
    element: (
      <AuthProvider>
        <Layout />
      </AuthProvider>
    ),
    children: allPages.map((p) => ({
      path: p.path,
      Component: p.component,
    })),
  },
]);

createRoot(document.getElementById("root")).render(
  <StrictMode>
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <RouterProvider router={router} />
    </ThemeProvider>
  </StrictMode>,
);
