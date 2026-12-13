import dayjs from "./dayjs";

export function dateTime(value) {
  return value ? dayjs.utc(value).tz("Europe/Budapest").format("YYYY. MM. DD. HH:mm") : "—";
}

export function money(value) {
  return value == null ? "—" : Number(value).toLocaleString("hu-HU") + " Ft";
}

export function userName(user) {
  return [user.lastName, user.firstName].filter(Boolean).join(" ") || user.userName || `#${user.id}`;
}

export const roleLabels = {
  Customer: "Felhasználó", Courier: "Futár", WarehouseOperator: "Raktáros", Admin: "Adminisztrátor",
};

export const taskLabels = { Assigned: "Kiosztva", InProgress: "Folyamatban", Completed: "Lezárva" };
export const resultLabels = { Succeeded: "Sikeres", Failed: "Sikertelen", Transferred: "Átadva másik futárnak" };
