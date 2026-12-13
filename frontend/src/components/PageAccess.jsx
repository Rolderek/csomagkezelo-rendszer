import { Alert } from "@mui/material";
import { useAuth } from "../provider/AuthContext";

export default function PageAccess({ roles, children }) {
  const { user, isAuthenticated } = useAuth();
  if (!isAuthenticated) {
    return <Alert severity="info">A funkcióhoz jelentkezz be a kezdőlapon.</Alert>;
  }
  if (roles && !roles.includes(user.role)) {
    return <Alert severity="error">Ehhez a funkcióhoz nincs jogosultságod.</Alert>;
  }
  return children;
}
