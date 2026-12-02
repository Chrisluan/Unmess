import React, { useState, useEffect, useRef } from "react";

import * as Yup from "yup";
import { Formik, Form, Field } from "formik";
import { toast } from "react-toastify";

import makeStyles from '@mui/styles/makeStyles';
import Button from "@mui/material/Button";
import TextField from "@mui/material/TextField";
import Dialog from "@mui/material/Dialog";
import DialogActions from "@mui/material/DialogActions";
import DialogContent from "@mui/material/DialogContent";
import DialogTitle from "@mui/material/DialogTitle";
import CircularProgress from "@mui/material/CircularProgress";

import { i18n } from "../../translate/i18n";

import api from "../../services/api";
import toastError from "../../errors/toastError";
import ColorPicker from "../ColorPicker";
import { IconButton, InputAdornment, FormControlLabel, Switch, Typography } from "@mui/material";
import { Colorize } from "@mui/icons-material";

const useStyles = makeStyles(theme => ({
	root: {
		display: "flex",
		flexWrap: "wrap",
	},
	textField: {
		marginRight: theme.spacing(1),
		flex: 1,
	},

	btnWrapper: {
		position: "relative",
	},

	buttonProgress: {
		color: theme.palette.primary.main,
		position: "absolute",
		top: "50%",
		left: "50%",
		marginTop: -12,
		marginLeft: -12,
	},
	formControl: {
		margin: theme.spacing(1),
		minWidth: 120,
	},
	colorAdorment: {
		width: 20,
		height: 20,
	},
}));

const COR_DO_SETOR = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i;

const QueueSchema = Yup.object().shape({
	name: Yup.string()
		.trim()
		.min(2, () => i18n.t("backendErrors.ERR_QUEUE_INVALID_NAME"))
		.max(50, () => i18n.t("backendErrors.ERR_QUEUE_INVALID_NAME"))
		.required(() => i18n.t("backendErrors.ERR_QUEUE_INVALID_NAME")),
	color: Yup.string()
		.trim()
		.matches(COR_DO_SETOR, () => i18n.t("backendErrors.ERR_QUEUE_INVALID_COLOR"))
		.required(() => i18n.t("backendErrors.ERR_QUEUE_INVALID_COLOR")),
	greetingMessage: Yup.string().nullable(),
});

const QueueModal = ({ open, onClose, queueId }) => {
	const classes = useStyles();

	const initialState = {
		name: "",
		color: "",
		greetingMessage: "",
		isDefault: false,
	};

	const [colorPickerModalOpen, setColorPickerModalOpen] = useState(false);
	const [queue, setQueue] = useState(initialState);
	const greetingRef = useRef();

	useEffect(() => {
		(async () => {
			if (!queueId) return;
			try {
				const { data } = await api.get(`/queue/${queueId}`);
				setQueue({
					name: data.name ?? "",
					color: data.color ?? "",
					greetingMessage: data.greetingMessage ?? "",
					isDefault: Boolean(data.isDefault),
				});
			} catch (err) {
				toastError(err);
			}
		})();

		return () => {
			setQueue({
				name: "",
				color: "",
				greetingMessage: "",
				isDefault: false,
			});
		};
	}, [queueId, open]);

	const handleClose = () => {
		onClose();
		setQueue(initialState);
	};

	const handleSaveQueue = async values => {
		const queueData = {
			name: values.name.trim(),
			color: values.color.trim(),
			greetingMessage: values.greetingMessage ?? "",
			isDefault: Boolean(values.isDefault),
		};

		try {
			if (queueId) {
				await api.put(`/queue/${queueId}`, queueData);
			} else {
				await api.post("/queue", queueData);
			}
			toast.success(i18n.t("queueModal.success"));
			handleClose();
		} catch (err) {
			toastError(err);
		}
	};

	return (
		<div className={classes.root}>
			<Dialog open={open} onClose={handleClose} scroll="paper">
				<DialogTitle>
					{queueId
						? `${i18n.t("queueModal.title.edit")}`
						: `${i18n.t("queueModal.title.add")}`}
				</DialogTitle>
				<Formik
					initialValues={queue}
					enableReinitialize={true}
					validationSchema={QueueSchema}
					onSubmit={async values => {
						await handleSaveQueue(values);
					}}
				>
					{({ touched, errors, isSubmitting, values, setFieldValue }) => (
						<Form>
							<DialogContent dividers>
								<Field
									as={TextField}
									label={i18n.t("queueModal.form.name")}
									autoFocus
									name="name"
									error={touched.name && Boolean(errors.name)}
									helperText={touched.name && errors.name}
									variant="outlined"
									margin="dense"
									className={classes.textField}
								/>
								<Field
									as={TextField}
									label={i18n.t("queueModal.form.color")}
									name="color"
									id="color"
									onFocus={() => {
										setColorPickerModalOpen(true);
										greetingRef.current.focus();
									}}
									error={touched.color && Boolean(errors.color)}
									helperText={
										(touched.color && errors.color) ||
										i18n.t("queueModal.form.colorHelp")
									}
									InputProps={{
										startAdornment: (
											<InputAdornment position="start">
												<div
													style={{ backgroundColor: values.color }}
													className={classes.colorAdorment}
												></div>
											</InputAdornment>
										),
										endAdornment: (
											<IconButton
												size="small"
												aria-label={i18n.t("queueModal.form.color")}
												onClick={() => setColorPickerModalOpen(true)}
											>
												<Colorize />
											</IconButton>
										),
									}}
									variant="outlined"
									margin="dense"
								/>
								<ColorPicker
									open={colorPickerModalOpen}
									handleClose={() => setColorPickerModalOpen(false)}
									currentColor={values.color}
									onChange={color => setFieldValue("color", color)}
								/>
								<div>
									<Field
										as={TextField}
										label={i18n.t("queueModal.form.greetingMessage")}
										multiline
										inputRef={greetingRef}
										rows={5}
										fullWidth
										name="greetingMessage"
										error={
											touched.greetingMessage && Boolean(errors.greetingMessage)
										}
										helperText={
											(touched.greetingMessage && errors.greetingMessage) ||
											i18n.t("queueModal.form.greetingHelp")
										}
										variant="outlined"
										margin="dense"
									/>
								</div>
								<div style={{ marginTop: 8 }}>
									<FormControlLabel
										label={i18n.t("queueModal.form.isDefault")}
										control={
											<Field
												as={Switch}
												type="checkbox"
												name="isDefault"
												checked={values.isDefault}
												color="primary"
											/>
										}
									/>
									<Typography variant="caption" color="textSecondary" display="block">
										{i18n.t("queueModal.form.isDefaultHelp")}
									</Typography>
								</div>
							</DialogContent>
							<DialogActions>
								<Button
									onClick={handleClose}
									color="inherit"
									disabled={isSubmitting}
								>
									{i18n.t("queueModal.buttons.cancel")}
								</Button>
								<Button
									type="submit"
									color="primary"
									disabled={isSubmitting}
									variant="contained"
									className={classes.btnWrapper}
								>
									{queueId
										? `${i18n.t("queueModal.buttons.okEdit")}`
										: `${i18n.t("queueModal.buttons.okAdd")}`}
									{isSubmitting && (
										<CircularProgress
											size={24}
											className={classes.buttonProgress}
										/>
									)}
								</Button>
							</DialogActions>
						</Form>
					)}
				</Formik>
			</Dialog>
		</div>
	);
};

export default QueueModal;
