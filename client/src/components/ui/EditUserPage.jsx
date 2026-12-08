import React, { useEffect, useState } from "react";
import { Button } from "@/components/ui/button";
import { apiClient } from "@/lib/api";

const INPUT_CLASS_NAME =
  "h-9 w-full rounded-lg border border-input bg-background px-3 text-sm focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:outline-none disabled:cursor-not-allowed disabled:opacity-50";

export function EditUserPage({ user, userToEdit, onCancel, onUpdated }) {
  const [values, setValues] = useState({
    name: userToEdit.name ?? "",
    role: userToEdit.role ?? "",
  });
  const [roles, setRoles] = useState([]);
  const [isLoadingRoles, setIsLoadingRoles] = useState(true);
  const [rolesLoadFailed, setRolesLoadFailed] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState("");

  useEffect(() => {
    if (!user?.token) {
      setErrorMessage("Your session token is missing. Please sign in again.");
      setIsLoadingRoles(false);
      setRolesLoadFailed(true);
      return;
    }

    const controller = new AbortController();

    const loadRoles = async () => {
      setIsLoadingRoles(true);
      setRolesLoadFailed(false);
      setErrorMessage("");

      try {
        const response = await apiClient.get("/api/v1/roles", {
          headers: { Authorization: `Bearer ${user.token}` },
          signal: controller.signal,
        });

        if (
          !Array.isArray(response.data) ||
          response.data.some((role) => typeof role !== "string")
        ) {
          throw new Error("The server returned an invalid roles response.");
        }

        setRoles([...new Set(response.data.filter((role) => role.trim()))]);
      } catch (error) {
        if (controller.signal.aborted) return;
        setRolesLoadFailed(true);

        if (error.response?.status === 401) {
          setErrorMessage("Your session has expired. Please sign in again.");
        } else if (error.response?.status === 403) {
          setErrorMessage("You do not have permission to view roles.");
        } else if (error.response) {
          const responseData = error.response.data;
          const responseMessage =
            typeof responseData === "string"
              ? responseData
              : responseData?.message ||
                responseData?.error ||
                responseData?.Error ||
                responseData?.title;
          setErrorMessage(
            responseMessage || `Could not load roles (status ${error.response.status}).`
          );
        } else if (error.request) {
          setErrorMessage("Could not reach the server while loading roles.");
        } else {
          setErrorMessage(error.message || "Could not load roles.");
        }
      } finally {
        if (!controller.signal.aborted) setIsLoadingRoles(false);
      }
    };

    loadRoles();
    return () => controller.abort();
  }, [user?.token]);

  const availableRoles = [...new Set(
    [...roles, userToEdit.role].filter(
      (role) =>
        typeof role === "string" &&
        role.trim() &&
        role.toLowerCase() !== "admin"
    )
  )];

  const updateValue = (field) => (event) => {
    setValues((current) => ({ ...current, [field]: event.target.value }));
  };

  const handleSubmit = async (event) => {
    event.preventDefault();
    setErrorMessage("");

    if (!user?.token) {
      setErrorMessage("Your session token is missing. Please sign in again.");
      return;
    }

    const name = values.name.trim();
    if (!name || !values.role) {
      setErrorMessage("Name and role are required.");
      return;
    }

    setIsSubmitting(true);
    let updatedUser;

    try {
      const response = await apiClient.put(
        `/api/v1/users/${encodeURIComponent(userToEdit.id)}`,
        { name, role: values.role },
        { headers: { Authorization: `Bearer ${user.token}` } }
      );
      updatedUser = response.data;
    } catch (error) {
      if (error.response?.status === 401) {
        setErrorMessage("Your session has expired. Please sign in again.");
      } else if (error.response?.status === 403) {
        setErrorMessage("You do not have permission to update users.");
      } else if (error.response) {
        const responseData = error.response.data;
        const responseMessage =
          typeof responseData === "string"
            ? responseData
            : responseData?.message ||
              responseData?.error ||
              responseData?.Error ||
              responseData?.title;
        setErrorMessage(
          responseMessage || `User update failed (status ${error.response.status}).`
        );
      } else if (error.request) {
        setErrorMessage("Could not reach the server while updating the user.");
      } else {
        setErrorMessage(error.message || "Could not update the user.");
      }
    } finally {
      setIsSubmitting(false);
    }

    if (updatedUser) onUpdated(updatedUser);
  };

  return (
    <div>
      <Button
        type="button"
        variant="outline"
        className="mb-4"
        onClick={onCancel}
        disabled={isSubmitting}
      >
        Back to users
      </Button>

      <section className="rounded-xl border border-border bg-card p-4 shadow-xs md:p-6">
        <h2 className="mb-4 text-lg font-medium">Edit user</h2>
        <form onSubmit={handleSubmit} className="space-y-5">
          <div className="grid gap-4 sm:grid-cols-2">
            <div className="space-y-1.5">
              <label htmlFor="edit-user-name" className="block text-sm font-medium">
                Name <span aria-hidden="true">*</span>
              </label>
              <input
                id="edit-user-name"
                name="name"
                type="text"
                value={values.name}
                onChange={updateValue("name")}
                required
                disabled={isSubmitting}
                className={INPUT_CLASS_NAME}
              />
            </div>

            <div className="space-y-1.5">
              <label htmlFor="edit-user-role" className="block text-sm font-medium">
                Role <span aria-hidden="true">*</span>
              </label>
              <select
                id="edit-user-role"
                name="role"
                value={values.role}
                onChange={updateValue("role")}
                required
                disabled={isSubmitting || isLoadingRoles || rolesLoadFailed}
                className={INPUT_CLASS_NAME}
              >
                {availableRoles.map((role) => (
                  <option key={role} value={role}>{role}</option>
                ))}
              </select>
            </div>
          </div>

          {errorMessage && (
            <p role="alert" className="text-sm text-destructive">
              {errorMessage}
            </p>
          )}
          <div className="flex justify-end border-t border-border pt-4">
            <Button
              type="submit"
              disabled={isSubmitting || isLoadingRoles || rolesLoadFailed}
            >
              {isSubmitting ? "Saving..." : "Save changes"}
            </Button>
          </div>
        </form>
      </section>
    </div>
  );
}
