import React, { useState, useEffect } from "react";
import * as Yup from "yup";
import { Formik, Form, Field } from "formik";
import { toast } from "react-toastify";

import makeStyles from '@mui/styles/makeStyles';

import {
	Dialog,
	DialogContent,
	DialogTitle,
	Button,
	DialogActions,
	CircularProgress,
	TextField,
	Switch,
	FormControlLabel,
} from "@mui/material";

import api from "../../services/api";
import Tooltip from "@mui/material/Tooltip";

import { i18n } from "../../translate/i18n";
import toastError from "../../errors/toastError";
import QueueSelect from "../QueueSelect";

const useStyles = makeStyles(theme => ({
	root: {
		display: "flex",
		flexWrap: "wrap",
	},

	multFieldLine: {
		display: "flex",
		"& > *:not(:last-child)": {
			marginRight: theme.spacing(1),
		},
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
}));

const SessionSchema = Yup.object().shape({
	name: Yup.string()
		.min(2, "Too Short!")
		.max(50, "Too Long!")
		.required("Required"),
});

const initialState = {
	name: "",
	greetingMessage: "",
	farewellMessage: "",
	isDefault: false,
};

const WhatsAppModal = ({ open, onClose, whatsAppId }) => {
	const classes = useStyles();
	const [whatsApp, setWhatsApp] = useState(initialState);
	const [selectedQueueIds, setSelectedQueueIds] = useState([]);

	useEffect(() => {
		if (!open) return;

		const fetchSession = async () => {
			if (!whatsAppId) {
				setWhatsApp(initialState);
				setSelectedQueueIds([]);
				return;
			}

			try {
				const { data } = await api.get(`whatsapp/${whatsAppId}`);
				setWhatsApp({
					name: data.name ?? "",
					greetingMessage: data.greetingMessage ?? "",
					farewellMessage: data.farewellMessage ?? "",
					isDefault: Boolean(data.isDefault),
				});
				setSelectedQueueIds(data.queues?.map(queue => queue.id) ?? []);
			} catch (err) {
				toastError(err);
			}
		};
		fetchSession();
	}, [whatsAppId, open]);

	const handleSaveWhatsApp = async values => {
		const whatsappData = {
			name: values.name,
			greetingMessage: values.greetingMessage,
			farewellMessage: values.farewellMessage,
			isDefault: values.isDefault,
			queueIds: selectedQueueIds,
		};

		try {
			if (whatsAppId) {
				await api.put(`/whatsapp/${whatsAppId}`, whatsappData);
			} else {
				await api.post("/whatsapp", whatsappData);
			}
			toast.success(i18n.t("whatsappModal.success"));
			handleClose();
		} catch (err) {
			toastError(err);
		}
	};

	const handleClose = () => {
		onClose();
		setWhatsApp(initialState);
		setSelectedQueueIds([]);
	};

	return (
		<div className={classes.root}>
			<Dialog
				open={open}
				onClose={handleClose}
				maxWidth="sm"
				fullWidth
				scroll="paper"
			>
				<DialogTitle>
					{whatsAppId
						? i18n.t("whatsappModal.title.edit")
						: i18n.t("whatsappModal.title.add")}
				</DialogTitle>
				<Formik
					initialValues={whatsApp}
					enableReinitialize={true}
					validationSchema={SessionSchema}
					onSubmit={async values => {
						await handleSaveWhatsApp(values);
					}}
				>
					{({ values, touched, errors, isSubmitting }) => (
						<Form>
							<DialogContent dividers>
								<div className={classes.multFieldLine}>
									<Field
										as={TextField}
										label={i18n.t("whatsappModal.form.name")}
										autoFocus
										name="name"
										error={touched.name && Boolean(errors.name)}
										helperText={
											(touched.name && errors.name) ||
											i18n.t("whatsappModal.form.nameHelp")
										}
										variant="outlined"
										margin="dense"
										className={classes.textField}
									/>
									<Tooltip title={i18n.t("whatsappModal.form.defaultHelp")} arrow>
										<FormControlLabel
											control={
												<Field
													as={Switch}
													color="primary"
													name="isDefault"
													checked={values.isDefault}
												/>
											}
											label={i18n.t("whatsappModal.form.default")}
										/>
									</Tooltip>
								</div>
								<div>
									<Field
										as={TextField}
										label={i18n.t("whatsappModal.form.greetingMessage")}
										multiline
										rows={4}
										fullWidth
										name="greetingMessage"
										error={
											touched.greetingMessage && Boolean(errors.greetingMessage)
										}
										helperText={
											(touched.greetingMessage && errors.greetingMessage) ||
											i18n.t("whatsappModal.form.greetingHelp")
										}
										variant="outlined"
										margin="dense"
									/>
								</div>
								<div>
									<Field
										as={TextField}
										label={i18n.t("whatsappModal.form.farewellMessage")}
										multiline
										rows={4}
										fullWidth
										name="farewellMessage"
										error={
											touched.farewellMessage && Boolean(errors.farewellMessage)
										}
										helperText={
											(touched.farewellMessage && errors.farewellMessage) ||
											i18n.t("whatsappModal.form.farewellHelp")
										}
										variant="outlined"
										margin="dense"
									/>
								</div>
								<QueueSelect
									label={i18n.t("whatsappModal.form.queues")}
									helperText={i18n.t("whatsappModal.form.queuesHelp")}
									selectedQueueIds={selectedQueueIds}
									onChange={selectedIds => setSelectedQueueIds(selectedIds)}
								/>
							</DialogContent>
							<DialogActions>
								<Button
									onClick={handleClose}
									color="inherit"
									disabled={isSubmitting}
								>
									{i18n.t("whatsappModal.buttons.cancel")}
								</Button>
								<Button
									type="submit"
									color="primary"
									disabled={isSubmitting}
									variant="contained"
									className={classes.btnWrapper}
								>
									{whatsAppId
										? i18n.t("whatsappModal.buttons.okEdit")
										: i18n.t("whatsappModal.buttons.okAdd")}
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

export default React.memo(WhatsAppModal);
