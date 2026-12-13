import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router";
import { jwtDecode } from "jwt-decode";
import { postData, putData, endpoints } from "../api/apiCalls";
import { ROLES } from "../constants/constants";
import { AuthContext } from "./AuthContext";

function readUser(token) {
  if (!token) { return null; }
  try {
    const user = jwtDecode(token);
    if (!Number.isInteger(Number(user.id)) || Number(user.id) <= 0 || typeof user.exp !== "number" ||
        !Number.isFinite(user.exp) || user.exp * 1000 <= Date.now()) { return null; }
    return user;
  } catch {
    return null;
  }
}

const AuthProvider = ({ children }) => {
  const [token, setToken] = useState(() => localStorage.getItem("csomagkezelo_token") || "");
  const [user, setUser] = useState(() => readUser(token));
  const [alert, setAlert] = useState(() => token && !user
    ? { message: "Érvénytelen vagy lejárt munkamenet! Jelentkezz be újra, vagy lépj ki a vendégfeladáshoz.", severity: "error" }
    : undefined);
  const sessionVersion = useRef(0);
  const navigate = useNavigate();
  const hasSession = !!token;
  const isAuthenticated = user != null;
  const isAdmin = isAuthenticated && user.role === ROLES.ADMIN;
  const isCourier = isAuthenticated && user.role === ROLES.COURIER;
  const isCustomer = isAuthenticated && user.role === ROLES.CUSTOMER;
  const isWarehouseOperator = isAuthenticated && user.role === ROLES.WAREHOUSE_OPERATOR;

  useEffect(() => {
    if (!user) { return; }
    const timer = setTimeout(() => {
      sessionVersion.current += 1;
      setUser(null);
      setAlert({ message: "A munkamenet lejárt. Jelentkezz be újra, vagy lépj ki a vendégfeladáshoz.", severity: "error" });
    }, Math.max(0, user.exp * 1000 - Date.now()));
    return () => clearTimeout(timer);
  }, [user]);

  useEffect(() => {
    function expireSession() {
      sessionVersion.current += 1;
      setUser(null);
      setAlert({ message: "A munkamenet már nem érvényes. Jelentkezz be újra, vagy jelentkezz ki a vendégfunkciókhoz.", severity: "error" });
    }
    window.addEventListener("csomagkezelo-session-expired", expireSession);
    return () => window.removeEventListener("csomagkezelo-session-expired", expireSession);
  }, []);

  useEffect(() => {
    function syncSession(event) {
      if (event.storageArea !== localStorage ||
          (event.key !== "csomagkezelo_token" && event.key !== null)) { return; }
      const activeToken = localStorage.getItem("csomagkezelo_token") || "";
      const activeUser = readUser(activeToken);
      sessionVersion.current += 1;
      setToken(activeToken);
      setUser(activeUser);
      setAlert(activeToken && !activeUser
        ? { message: "Érvénytelen vagy lejárt munkamenet! Jelentkezz be újra, vagy lépj ki a vendégfeladáshoz.", severity: "error" }
        : undefined);
    }
    window.addEventListener("storage", syncSession);
    return () => window.removeEventListener("storage", syncSession);
  }, []);

  function setupSession(activeToken) {
    const activeUser = readUser(activeToken);
    if (!activeUser) { throw new Error("Érvénytelen vagy lejárt munkamenet!"); }
    sessionVersion.current += 1;
    localStorage.setItem("csomagkezelo_token", activeToken);
    setToken(activeToken);
    setUser(activeUser);
  }

  function logIn(username, password) {
    return postData(endpoints.loginUser, { username, password }, true)
      .then((data) => {
        setupSession(data.token);
        setAlert({ message: "Sikeres bejelentkezés!", severity: "success" });
      })
      .catch((error) => setAlert({ message: error.message || "Hiba a bejelentkezés során!", severity: "error" }));
  }

  function register(formData) {
    return postData(endpoints.registerUser, formData, true)
      .then(() => {
        setAlert({ message: "Sikeres regisztráció!", severity: "success" });
        navigate("/#belepes");
      })
      .catch((error) => setAlert({ message: error.message || "Hiba a regisztráció során!", severity: "error" }));
  }

  function updateUser(formData) {
    const requestToken = token;
    const requestUserId = Number(user.id);
    const requestSession = sessionVersion.current;
    return putData(endpoints.updateUser + "/" + requestUserId, formData)
      .then((updatedUser) => {
        if (requestSession !== sessionVersion.current ||
            localStorage.getItem("csomagkezelo_token") !== requestToken || !readUser(requestToken)) { return; }
        setUser((current) => current && Number(current.id) === requestUserId
          ? { ...current, ...updatedUser } : current);
        setAlert({ message: "Profil sikeresen frissítve!", severity: "success" });
      });
  }

  function logOut() {
    sessionVersion.current += 1;
    localStorage.removeItem("csomagkezelo_token");
    setToken("");
    setUser(null);
    setAlert({ message: "Sikeres kijelentkezés!", severity: "info" });
    navigate("/");
  }

  return (
    <AuthContext.Provider value={{
      token, user: user || { role: ROLES.GUEST }, hasSession,
      isAuthenticated, isAdmin, isCourier, isCustomer, isWarehouseOperator,
      logIn, logOut, register, updateUser, alert, setAlert,
    }}>
      {children}
    </AuthContext.Provider>
  );
};

export default AuthProvider;
