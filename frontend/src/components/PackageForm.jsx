import { useEffect, useRef, useState } from "react";
import { Alert, Button, Checkbox, FormControlLabel, MenuItem, Stack, TextField, Typography } from "@mui/material";
import { useAuth } from "../provider/AuthContext";
import { getData, postData } from "../api/apiCalls";
import PackageFields from "./PackageFields";
import { packagePayload, packageValues } from "../utils/package";
import { downloadPdf } from "../utils/download";
import { money, userName } from "../utils/display";
import dayjs from "../utils/dayjs";

export default function PackageForm() {
  const { user, isAuthenticated, isAdmin, isWarehouseOperator } = useAuth();
  const [values, setValues] = useState(() => packageValues());
  const [onBehalf, setOnBehalf] = useState(false);
  const [senderId, setSenderId] = useState("");
  const [customers, setCustomers] = useState([]);
  const [customerSearch, setCustomerSearch] = useState("");
  const [findingCustomers, setFindingCustomers] = useState(false);
  const [errors, setErrors] = useState({});
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState(null);
  const sending = useRef(false);

  useEffect(() => {
    if (!isAuthenticated || !user.id || onBehalf) { return; }
    let cancelled = false;
    getData(`User/${user.id}`).then((profile) => {
      if (!cancelled) {
        setValues((current) => ({ ...current, senderName: userName(profile), senderAddress: profile.address || "",
          senderPhoneNumber: profile.phoneNumber || "" }));
      }
    }).catch((failure) => { if (!cancelled) { setError(failure.message); } });
    return () => { cancelled = true; };
  }, [isAuthenticated, user.id, onBehalf]);

  async function changeOnBehalf(event) {
    const enabled = event.target.checked;
    setOnBehalf(enabled);
    setSenderId("");
    setCustomerSearch("");
    setValues((current) => ({ ...current, senderName: "", senderAddress: "", senderPhoneNumber: "" }));
    if (enabled) {
      await findCustomers("");
    }
  }

  async function findCustomers(search = customerSearch) {
    setFindingCustomers(true);
    setError("");
    try {
      const items = await getData("User/customers", { search: search.trim() });
      setCustomers((current) => {
        const selected = current.find((item) => item.id === Number(senderId));
        return selected && !items.some((item) => item.id === selected.id) ? [selected, ...items] : items;
      });
    } catch (failure) { setError(failure.message); }
    finally { setFindingCustomers(false); }
  }

  function chooseSender(event) {
    const id = event.target.value;
    setSenderId(id);
    const customer = customers.find((item) => item.id === Number(id));
    setValues((current) => ({ ...current, senderName: customer ? userName(customer) : "",
      senderAddress: customer?.address || "", senderPhoneNumber: customer?.phoneNumber || "" }));
  }

  async function submit(event) {
    event.preventDefault();
    if (sending.current) { return; }
    sending.current = true;
    setBusy(true);
    setError("");
    setErrors({});
    try {
      setResult(await postData("Package", {
        ...packagePayload(values), onBehalfOfCustomer: onBehalf,
        ...(onBehalf ? { senderId: senderId ? Number(senderId) : null } : {}),
      }));
    } catch (failure) {
      setError(failure.message);
      setErrors(failure.errors || {});
    } finally {
      sending.current = false;
      setBusy(false);
    }
  }

  if (result) {
    return (
      <Stack spacing={2}>
        <Typography component="h1" variant="h5">Sikeres csomagelőjegyzés</Typography>
        <TextField label="Csomagazonosító" value={result.trackingNumber} slotProps={{ input: { readOnly: true } }} />
        <Typography>Szállítási díj: {money(result.shippingCost)}. A díjat a címzett kézbesítéskor fizeti.</Typography>
        <Typography>A vendégcímkét most töltsd le. Személyes adatokat tartalmazó későbbi letöltéshez saját fiók vagy adminjog szükséges.</Typography>
        <Stack direction="row" spacing={1} sx={{ flexWrap: "wrap", gap: 1 }}>
          {result.labelPdf && <Button variant="outlined" onClick={() => downloadPdf(result.labelPdf, `csomag-${result.trackingNumber}.pdf`)}>PDF-címke letöltése</Button>}
          <Button component="a" href={`/?trackingNumber=${encodeURIComponent(result.trackingNumber)}`}>Csomag követése</Button>
          <Button onClick={() => {
            setResult(null);
            setValues((current) => ({ ...packageValues(), senderName: current.senderName,
              senderAddress: current.senderAddress, senderPhoneNumber: current.senderPhoneNumber }));
          }}>Új csomag</Button>
        </Stack>
      </Stack>
    );
  }

  return (
    <Stack component="form" onSubmit={submit} spacing={2} sx={{ maxWidth: 1000 }}>
      <Typography component="h1" variant="h5">Csomagfeladás</Typography>
      <Typography variant="body2">S: 1000 Ft, M: 2000 Ft, L: 4000 Ft. A felvétel legkorábban a következő napra kérhető.</Typography>
      {!isAuthenticated && <Alert severity="info">Regisztráció nélkül is küldhetsz csomagot regisztráció nélküli címzettnek.</Alert>}
      {error && <Alert severity="error">{error}</Alert>}
      {(isAdmin || isWarehouseOperator) && <FormControlLabel label="Feladás ügyfél nevében" control={<Checkbox checked={onBehalf} onChange={changeOnBehalf} disabled={busy} />} />}
      {onBehalf && <>
        <Stack direction={{ xs: "column", sm: "row" }} spacing={1}>
          <TextField label="Ügyfél neve vagy e-mail-címe" value={customerSearch} disabled={busy || findingCustomers} onChange={(event) => setCustomerSearch(event.target.value)} />
          <Button type="button" disabled={busy || findingCustomers} onClick={() => findCustomers()}>Ügyfél keresése</Button>
        </Stack>
        <TextField select label="Feladó fiókja" value={senderId} onChange={chooseSender} disabled={busy || findingCustomers}>
          <MenuItem value="">Vendég ügyfél – az adatokat kézzel adom meg</MenuItem>
          {customers.map((customer) => <MenuItem key={customer.id} value={customer.id}>{userName(customer)} – {customer.email}</MenuItem>)}
        </TextField>
      </>}
      <PackageFields values={values} onChange={setValues} errors={errors} disabled={busy}
        minimumDate={dayjs().tz("Europe/Budapest").add(1, "day").format("YYYY-MM-DD")} />
      <Button type="submit" variant="contained" disabled={busy}>{busy ? "Mentés…" : "Előjegyzés mentése"}</Button>
    </Stack>
  );
}
