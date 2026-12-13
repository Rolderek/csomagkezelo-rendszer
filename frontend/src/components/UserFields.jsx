import { Box, TextField } from "@mui/material";

const fields = [
  ["userName", "Felhasználónév"], ["lastName", "Vezetéknév"], ["firstName", "Keresztnév"],
  ["email", "E-mail-cím"], ["phoneNumber", "Telefonszám"], ["address", "Lakcím"],
];

export default function UserFields({ values, onChange, disabled = false, errors = {}, phoneRequired = false }) {
  return (
    <Box sx={{ display: "grid", gridTemplateColumns: { xs: "1fr", sm: "1fr 1fr" }, gap: 2 }}>
      {fields.map(([name, label]) => (
        <TextField key={name} name={name} label={label} value={values[name] || ""} disabled={disabled}
          required={name !== "phoneNumber" || phoneRequired} type={name === "email" ? "email" : "text"}
          error={!!errors[name]} helperText={errors[name]}
          onChange={(event) => onChange({ ...values, [name]: event.target.value })} />
      ))}
    </Box>
  );
}
