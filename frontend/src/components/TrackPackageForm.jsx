import { useEffect, useState } from "react";
import { useSearchParams } from "react-router";
import { Alert, Button, Stack, TextField } from "@mui/material";
import { getData } from "../api/apiCalls";
import StatusTimeline from "./StatusTimeline";

export default function TrackPackageForm() {
  const [searchParams, setSearchParams] = useSearchParams();
  const trackingNumber = searchParams.get("trackingNumber") || "";
  const [input, setInput] = useState(null);
  const [requestId, setRequestId] = useState(0);
  const [response, setResponse] = useState(null);
  const [inputError, setInputError] = useState("");
  const busy = !!trackingNumber && (response?.number !== trackingNumber || response?.requestId !== requestId);
  const error = inputError || (trackingNumber && !busy ? response?.error : "");

  useEffect(() => {
    if (!trackingNumber) { return; }
    let cancelled = false;
    getData("Package/track", { trackingNumber }, true).then((result) => {
      if (!cancelled) { setResponse({ number: trackingNumber, requestId, result }); }
    }).catch((failure) => {
      if (!cancelled) { setResponse({ number: trackingNumber, requestId, error: failure.message }); }
    });
    return () => { cancelled = true; };
  }, [trackingNumber, requestId]);

  function submit(event) {
    event.preventDefault();
    const number = (input ?? trackingNumber).trim();
    if (!number) { setInputError("Add meg a csomagazonosítót!"); return; }
    setInputError("");
    setInput(null);
    if (number === trackingNumber) { setRequestId((value) => value + 1); }
    else { setSearchParams({ trackingNumber: number }); }
  }

  return (
    <Stack spacing={2}>
      <Stack component="form" onSubmit={submit} direction={{ xs: "column", sm: "row" }} spacing={1}>
        <TextField label="Csomagazonosító" fullWidth value={input ?? trackingNumber} onChange={(event) => setInput(event.target.value)} disabled={busy} />
        <Button type="submit" variant="contained" disabled={busy}>{busy ? "Keresés…" : "Keresés"}</Button>
      </Stack>
      {error && <Alert severity="error">{error}</Alert>}
      <StatusTimeline result={!busy && trackingNumber ? response?.result : null} />
    </Stack>
  );
}
