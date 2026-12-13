import axios from "axios";

export const controllers = { AUTH: "Auth", PACKAGE: "Package", USER: "User" };
export const endpoints = {
  registerUser: "Auth/register", loginUser: "Auth/login", createPackage: "Package",
  trackPackage: "Package/track", getUserById: "User", updateUser: "User/update",
};

export const instance = axios.create({
  baseURL: import.meta.env.VITE_API_URL || "https://localhost:7259/api",
  headers: { "Content-Type": "application/json" },
});

function apiError(error) {
  const data = error.response?.data;
  const result = new Error(typeof data === "string" ? data : data?.errors
    ? "Ellenőrizd a megadott adatokat!" : data?.detail || "A kérés nem sikerült. Ellenőrizd a szerverkapcsolatot!");
  result.status = error.response?.status;
  result.errors = {};
  for (const [key, messages] of Object.entries(data?.errors || {})) {
    const field = key.charAt(0).toLowerCase() + key.slice(1);
    result.errors[field] = Array.isArray(messages) ? messages.join(" ") : String(messages);
  }
  if (Object.keys(result.errors).length > 0) {
    result.message = Object.values(result.errors).join(" ");
  }
  if (result.status === 403) {
    result.message = "Ehhez a művelethez nincs jogosultságod.";
  }
  const token = localStorage.getItem("csomagkezelo_token");
  if (
    result.status === 401 &&
    token &&
    error.config?.headers?.Authorization === "Bearer " + token
  ) {
    result.message = "A bejelentkezés lejárt vagy már nem érvényes. Jelentkezz be újra, vagy lépj ki a vendégfunkciókhoz.";
    window.dispatchEvent(new Event("csomagkezelo-session-expired"));
  }
  return result;
}

instance.interceptors.response.use((response) => response, (error) => Promise.reject(apiError(error)));

function authHeaders(publicRequest = false) {
  const token = localStorage.getItem("csomagkezelo_token");
  return { Authorization: publicRequest || !token ? null : "Bearer " + token };
}

export const getData = async (endpoint, query = {}, publicRequest = false) =>
  (await instance.get(endpoint, { params: query, headers: authHeaders(publicRequest) })).data;

export const postData = async (endpoint, data, publicRequest = false) =>
  (await instance.post(endpoint, data, { headers: authHeaders(publicRequest) })).data;

export const putData = async (endpoint, data) =>
  (await instance.put(endpoint, data, { headers: authHeaders() })).data;

export const deleteData = async (endpoint, query) =>
  (await instance.delete(endpoint, { params: query, headers: authHeaders() })).data;

export const getBlob = async (endpoint) =>
  (await instance.get(endpoint, { headers: authHeaders(), responseType: "blob" })).data;
