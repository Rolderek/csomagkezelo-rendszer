import { useEffect, useState } from "react";
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography } from "@mui/material";
import { deleteData, getData, postData, putData } from "../../api/apiCalls";
import { userName } from "../../utils/display";

const emptyCar = { licensePlate: "", manufacturer: "", model: "", year: new Date().getFullYear(), capacity: 20 };

export default function AdminCars() {
  const [cars, setCars] = useState([]);
  const [couriers, setCouriers] = useState([]);
  const [revision, setRevision] = useState(0);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");
  const [editing, setEditing] = useState(null);
  const [assigning, setAssigning] = useState(null);
  const [courierId, setCourierId] = useState("");

  useEffect(() => {
    let cancelled = false;
    Promise.all([getData("CourierCar"), getData("User")]).then(([data, users]) => {
      if (!cancelled) { setCars(data); setCouriers(users.filter((item) => item.role === "Courier")); }
    }).catch((failure) => { if (!cancelled) { setError(failure.message); } })
      .finally(() => { if (!cancelled) { setLoading(false); } });
    return () => { cancelled = true; };
  }, [revision]);

  function reload() { setLoading(true); setError(""); setRevision((value) => value + 1); }

  async function save(event) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      const data = { licensePlate: editing.licensePlate, manufacturer: editing.manufacturer, model: editing.model,
        year: Number(editing.year), capacity: Number(editing.capacity) };
      if (editing.id) { await putData(`CourierCar/${editing.id}`, data); }
      else { await postData("CourierCar", data); }
      setEditing(null);
      setSuccess("Az autó adatait mentettük.");
      reload();
    } catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  async function assign(event) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      await putData(`CourierCar/${assigning.id}/assigncourier`, { courierId: Number(courierId) });
      setAssigning(null);
      setSuccess("A futárhoz az új autót rendeltük. A korábbi autó hozzárendelése megszűnt.");
      reload();
    } catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  async function changeCar(item, action) {
    const message = action === "archive" ? "Archiválod az autót? Előbb válaszd le róla a futárt." : "Leválasztod a futárt az autóról?";
    if (!window.confirm(message)) { return; }
    setBusy(true);
    setError("");
    try {
      if (action === "archive") { await deleteData(`CourierCar/${item.id}`); }
      else { await putData(`CourierCar/${item.id}/unassigncourier`); }
      setSuccess("A műveletet rögzítettük.");
      reload();
    } catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  return (
    <Stack spacing={2}>
      <Stack direction="row" spacing={1}><Button variant="outlined" disabled={busy} onClick={() => { setEditing({ ...emptyCar }); setError(""); }}>Új autó</Button><Button onClick={reload} disabled={loading || busy}>Frissítés</Button></Stack>
      {error && !editing && !assigning && <Alert severity="error">{error}</Alert>}{success && <Alert severity="success" onClose={() => setSuccess("")}>{success}</Alert>}
      {loading ? "Betöltés…" : <TableContainer><Table size="small" sx={{ minWidth: 850 }} aria-label="Futárautók">
        <TableHead><TableRow>{["Autó", "Gyártó / modell", "Évjárat", "Kapacitás", "Futár", "Állapot", "Művelet"].map((title) => <TableCell key={title}>{title}</TableCell>)}</TableRow></TableHead>
        <TableBody>{cars.map((car) => <TableRow key={car.id}>
          <TableCell>#{car.id} – {car.licensePlate}</TableCell><TableCell>{car.manufacturer} {car.model}</TableCell><TableCell>{car.year}</TableCell><TableCell>{car.capacity} helyegység</TableCell>
          <TableCell>{car.courierId ? userName(couriers.find((item) => item.id === car.courierId) || { id: car.courierId }) : "Nincs hozzárendelve"}</TableCell>
          <TableCell>{car.isActive ? "Aktív" : "Archivált"}</TableCell><TableCell><Stack spacing={1}>
            {car.isActive && <><Button disabled={busy} onClick={() => { setEditing({ ...car }); setError(""); }}>Módosítás</Button>
              <Button disabled={busy} onClick={() => { setAssigning(car); setCourierId(""); setError(""); }}>Futár / autócsere</Button>
              {car.courierId && <Button disabled={busy} onClick={() => changeCar(car, "unassign")}>Futár leválasztása</Button>}
              <Button disabled={busy} color="error" onClick={() => changeCar(car, "archive")}>Archiválás</Button></>}
          </Stack></TableCell>
        </TableRow>)}{cars.length === 0 && <TableRow><TableCell colSpan={7}>Nincs autó.</TableCell></TableRow>}</TableBody>
      </Table></TableContainer>}
      {editing && <Dialog open fullWidth maxWidth="sm" onClose={() => { if (!busy) { setEditing(null); } }}><Stack component="form" onSubmit={save}>
        <DialogTitle>{editing.id ? "Autó módosítása" : "Új autó"}</DialogTitle><DialogContent><Stack spacing={2} sx={{ pt: 1 }}>
          {error && <Alert severity="error">{error}</Alert>}{[["licensePlate", "Rendszám"], ["manufacturer", "Gyártó"], ["model", "Modell"], ["year", "Évjárat"], ["capacity", "Kapacitás (helyegység)"]].map(([name, label]) =>
            <TextField key={name} label={label} value={editing[name]} required disabled={busy} type={["year", "capacity"].includes(name) ? "number" : "text"}
              slotProps={{ htmlInput: { min: 1, max: name === "year" ? 9999 : undefined } }} onChange={(event) => setEditing({ ...editing, [name]: event.target.value })} />)}
        </Stack></DialogContent><DialogActions><Button disabled={busy} onClick={() => setEditing(null)}>Mégse</Button><Button type="submit" variant="contained" disabled={busy}>Mentés</Button></DialogActions>
      </Stack></Dialog>}
      {assigning && <Dialog open fullWidth maxWidth="sm" onClose={() => { if (!busy) { setAssigning(null); } }}><Stack component="form" onSubmit={assign}>
        <DialogTitle>Futár hozzárendelése – {assigning.licensePlate}</DialogTitle><DialogContent><Stack spacing={2} sx={{ pt: 1 }}>
          {error && <Alert severity="error">{error}</Alert>}<Typography>Az autó kapacitása: {assigning.capacity}. A szerver a meglévő foglalásokat és az autócsere feltételeit is ellenőrzi.</Typography>
          <TextField select label="Aktív futár" value={courierId} onChange={(event) => setCourierId(event.target.value)} required disabled={busy}>
            {couriers.filter((item) => item.isActive).map((item) => <MenuItem key={item.id} value={item.id}>{userName(item)}</MenuItem>)}
          </TextField>
        </Stack></DialogContent><DialogActions><Button disabled={busy} onClick={() => setAssigning(null)}>Mégse</Button><Button type="submit" variant="contained" disabled={busy || !courierId}>Hozzárendelés</Button></DialogActions>
      </Stack></Dialog>}
    </Stack>
  );
}
