import PageAccess from "../components/PageAccess";
import WarehouseDashboard from "../components/warehouse/WarehouseDashboard";
import { useAuth } from "../provider/AuthContext";

export default function Warehouse() {
  const { user } = useAuth();
  return <PageAccess roles={["WarehouseOperator", "Admin"]}><WarehouseDashboard key={user.id} /></PageAccess>;
}
