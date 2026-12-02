import React, { useEffect, useState } from "react";
import makeStyles from '@mui/styles/makeStyles';
import InputLabel from "@mui/material/InputLabel";
import MenuItem from "@mui/material/MenuItem";
import FormControl from "@mui/material/FormControl";
import FormHelperText from "@mui/material/FormHelperText";
import Select from "@mui/material/Select";
import Chip from "@mui/material/Chip";
import toastError from "../../errors/toastError";
import api from "../../services/api";
import { i18n } from "../../translate/i18n";

const useStyles = makeStyles(theme => ({
	chips: {
		display: "flex",
		flexWrap: "wrap",
	},
	chip: {
		margin: 2,
	},
	marcaDaCor: {
		display: "inline-block",
		width: 10,
		height: 10,
		borderRadius: "50%",
		marginRight: theme.spacing(1),
	},
}));

const QueueSelect = ({ selectedQueueIds, onChange, label, helperText }) => {
	const classes = useStyles();
	const [queues, setQueues] = useState([]);
	const rotulo = label || i18n.t("queueSelect.inputLabel");
	const selecionados = Array.isArray(selectedQueueIds) ? selectedQueueIds : [];

	useEffect(() => {
		(async () => {
			try {
				const { data } = await api.get("/queue");
				setQueues(data);
			} catch (err) {
				toastError(err);
			}
		})();
	}, []);

	const handleChange = e => {
		onChange(e.target.value);
	};

	return (
		<div style={{ marginTop: 6 }}>
			<FormControl fullWidth margin="dense" variant="outlined">
				<InputLabel>{rotulo}</InputLabel>
				<Select
					multiple
					label={rotulo}
					value={selecionados}
					onChange={handleChange}
					MenuProps={{
						anchorOrigin: {
							vertical: "bottom",
							horizontal: "left",
						},
						transformOrigin: {
							vertical: "top",
							horizontal: "left",
						},
					}}
					renderValue={selected => (
						<div className={classes.chips}>
							{selected?.length > 0 &&
								selected.map(id => {
									const queue = queues.find(q => q.id === id);
									return queue ? (
										<Chip
											key={id}
											size="small"
											variant="outlined"
											style={{ borderColor: queue.color }}
											icon={
												<span
													className={classes.marcaDaCor}
													style={{ backgroundColor: queue.color, marginLeft: 6, marginRight: 0 }}
												/>
											}
											label={queue.name}
											className={classes.chip}
										/>
									) : null;
								})}
						</div>
					)}
				>
					{queues.map(queue => (
						<MenuItem key={queue.id} value={queue.id}>
							<span
								className={classes.marcaDaCor}
								style={{ backgroundColor: queue.color }}
							/>
							{queue.name}
						</MenuItem>
					))}
				</Select>
				{helperText && <FormHelperText>{helperText}</FormHelperText>}
			</FormControl>
		</div>
	);
};

export default QueueSelect;
