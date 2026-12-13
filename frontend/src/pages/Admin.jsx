import { useState } from "react";
import { Stack, Tab, Tabs, Typography } from "@mui/material";
import PageAccess from "../components/PageAccess";
import AdminUsers from "../components/admin/AdminUsers";
import AdminPackages from "../components/admin/AdminPackages";
import AdminCars from "../components/admin/AdminCars";
import AdminStatistics from "../components/admin/AdminStatistics";

function Administration() {
  const [tab, setTab] = useState(0);
  return <Stack spacing={2}>
    <Typography component="h1" variant="h5">Adminisztráció</Typography>
    <Tabs value={tab} onChange={(_, value) => setTab(value)} variant="scrollable" aria-label="Adminisztrációs funkciók">
      <Tab label="Csomagok" /><Tab label="Felhasználók" /><Tab label="Futárautók" /><Tab label="Statisztikák" />
    </Tabs>
    {tab === 0 && <AdminPackages />}{tab === 1 && <AdminUsers />}{tab === 2 && <AdminCars />}{tab === 3 && <AdminStatistics />}
  </Stack>;
}

export default function Admin() { return <PageAccess roles={["Admin"]}><Administration /></PageAccess>; }
