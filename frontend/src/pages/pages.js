import { ALL_ROLES, ROLES } from "../constants/constants";
import Home from "./Home";
import Register from "./Register";
import CreatePackage from "./CreatePackage";
import MyPackages from "./MyPackages";
import Profile from "./Profile";
import Warehouse from "./Warehouse";
import Courier from "./Courier";
import Admin from "./Admin";

const members = [ROLES.CUSTOMER, ROLES.COURIER, ROLES.WAREHOUSE_OPERATOR, ROLES.ADMIN];

export const allPages = [
  { id: "home", name: "Kezdőlap", path: "/", component: Home, showInNavbar: true, roles: ALL_ROLES },
  { id: "createPackage", name: "Csomagfeladás", path: "/csomagfeladas", component: CreatePackage, showInNavbar: true, roles: ALL_ROLES },
  { id: "myPackages", name: "Saját csomagok", path: "/csomagjaim", component: MyPackages, showInNavbar: true, roles: members },
  { id: "warehouse", name: "Raktár", path: "/raktar", component: Warehouse, showInNavbar: true, roles: [ROLES.WAREHOUSE_OPERATOR, ROLES.ADMIN] },
  { id: "courier", name: "Futárfeladatok", path: "/futar", component: Courier, showInNavbar: true, roles: [ROLES.COURIER, ROLES.ADMIN] },
  { id: "admin", name: "Adminisztráció", path: "/admin", component: Admin, showInNavbar: true, roles: [ROLES.ADMIN] },
  { id: "profile", name: "Saját profil", path: "/profil", component: Profile, showInNavbar: true, roles: members },
  { id: "register", name: "Regisztráció", path: "/register", component: Register, showInNavbar: true, roles: [ROLES.GUEST] },
];
