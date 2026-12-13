import { Box, MenuItem, TextField } from "@mui/material";

const textFields = [
  ["senderName", "Feladó neve"], ["senderAddress", "Feladó címe"],
  ["senderPhoneNumber", "Feladó telefonszáma"], ["recipientName", "Címzett neve"],
  ["recipientAddress", "Címzett címe"], ["recipientPhoneNumber", "Címzett telefonszáma"],
  ["recipientEmail", "Címzett e-mail-címe"],
];

export default function PackageFields({ values, onChange, errors = {}, disabled = false, minimumDate }) {
  function change(event) {
    onChange({ ...values, [event.target.name]: event.target.value });
  }

  return (
    <Box sx={{ display: "grid", gridTemplateColumns: { xs: "1fr", sm: "1fr 1fr" }, gap: 2 }}>
      {textFields.map(([name, label]) => (
        <TextField key={name} name={name} label={label} required fullWidth value={values[name]}
          type={name === "recipientEmail" ? "email" : "text"} onChange={change}
          disabled={disabled} error={!!errors[name]} helperText={errors[name]} />
      ))}
      <TextField name="value" label="Csomag értéke (Ft)" type="number" required value={values.value}
        onChange={change} disabled={disabled} error={!!errors.value} helperText={errors.value}
        slotProps={{ htmlInput: { min: 0, max: 2147483647, step: 1 } }} />
      <TextField name="weight" label="Tömeg (gramm)" type="number" required value={values.weight}
        onChange={change} disabled={disabled} error={!!errors.weight} helperText={errors.weight}
        slotProps={{ htmlInput: { min: 1, max: 30000, step: 1 } }} />
      <TextField name="size" label="Méret" select value={values.size} onChange={change} disabled={disabled}
        error={!!errors.size} helperText={errors.size}>
        <MenuItem value="S">S – 1 helyegység</MenuItem><MenuItem value="M">M – 2 helyegység</MenuItem>
        <MenuItem value="L">L – 3 helyegység</MenuItem>
      </TextField>
      <TextField name="pickupDate" label="Felvétel napja" type="date" required value={values.pickupDate}
        onChange={change} disabled={disabled} error={!!errors.pickupDate} helperText={errors.pickupDate}
        slotProps={{ inputLabel: { shrink: true }, htmlInput: { min: minimumDate } }} />
      <TextField name="pickupSlot" label="Felvételi idősáv" select value={values.pickupSlot} onChange={change}
        disabled={disabled} error={!!errors.pickupSlot} helperText={errors.pickupSlot}>
        <MenuItem value="09:00-12:00">09:00–12:00</MenuItem><MenuItem value="12:00-16:00">12:00–16:00</MenuItem>
      </TextField>
    </Box>
  );
}
