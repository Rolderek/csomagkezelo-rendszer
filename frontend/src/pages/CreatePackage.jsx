import PackageForm from "../components/PackageForm";
import { useAuth } from "../provider/AuthContext";

export default function CreatePackage() {
  const { token, user } = useAuth();
  return <PackageForm key={`${token}:${user.id || "guest"}:${user.role}`} />;
}
