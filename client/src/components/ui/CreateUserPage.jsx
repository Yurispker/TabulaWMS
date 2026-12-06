import React, { useEffect, useState } from "react";
import { Button } from "@/components/ui/button";
import { apiClient } from "@/lib/api";

const INPUT_CLASS_NAME =
  "h-9 w-full rounded-lg border border-input bg-background px-3 text-sm focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:outline-none disabled:cursor-not-allowed disabled:opacity-50";

export function CreateUserPage({ user, onCancel, onCreated }) {
  const [form, setForm] = useState({
    name: "",
    email: "",
    password: "",
    role: "None",
  });
  const [roles, setRoles] = useState(["None"]);
  const [isLoadingRoles, setIsLoadingRoles] = useState(true);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState("");

  useEffect(() => {
    if (!user?.token) {
      setErrorMessage("Your session token is missing. Please sign in again.");
      setIsLoadingRoles(false);
      return;
    }

    const controller = new AbortController();

    const loadRoles = async () => {
      setIsLoadingRoles(true);
      setErrorMessage("");

      try {
        const response = await apiClient.get("/api/v1/roles", {
          headers: { Authorization: `Bearer ${user.token}` },
          signal: controller.signal,
        });

        if (!Array.isArray(response.data)) {
          throw new Error("The server returned an invalid roles response.");
        }

        const availableRoles = [...new Set(
          [
            "None",
            ...response.data.filter((role) =>
              role &&
              role !== "Admin"
            ),
          ]
        )]
          .sort((first, second) => {
            if (first === "None") return -1;
            if (second === "None") return 1;
            return first.localeCompare(second);
          });

        setRoles(availableRoles);
        setForm((current) => ({
          ...current,
          role: availableRoles.includes(current.role) ? current.role : "None",
        }));
      } catch (error) {
        if (controller.signal.aborted) return;

        if (error.response?.status === 401) {
          setErrorMessage("Your session has expired. Please sign in again.");
        } else if (error.response?.status === 403) {
          setErrorMessage("You do not have permission to view roles. The None role will be used.");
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

  const updateForm = (field) => (event) => {
    setForm((current) => ({ ...current, [field]: event.target.value }));
  };

  const handleCreateUser = async (event) => {
    event.preventDefault();
    setErrorMessage("");

    if (!user?.token) {
      setErrorMessage("Your session token is missing. Please sign in again.");
      return;
    }

    const name = form.name.trim();
    const email = form.email.trim();
    if (!name || !email || !form.password) {
      setErrorMessage("Name, Email, and Password are required.");
      return;
    }

    setIsSubmitting(true);
    let wasCreated = false;

    try {
      await apiClient.post(
        "/api/v1/auth/register",
        {
          name,
          email,
          password: form.password,
          role: form.role,
        },
        { headers: { Authorization: `Bearer ${user.token}` } }
      );
      wasCreated = true;
    } catch (error) {
      if (error.response?.status === 401) {
        setErrorMessage("Your session has expired. Please sign in again.");
      } else if (error.response?.status === 403) {
        setErrorMessage("You do not have permission to create users.");
      } else if (error.response) {
        const responseData = error.response.data;
        const responseMessage =
          typeof responseData === "string"
            ? responseData
            : responseData?.message || responseData?.error || responseData?.title;
        setErrorMessage(
          responseMessage || `User creation failed (status ${error.response.status}).`
        );
      } else if (error.request) {
        setErrorMessage("Could not reach the server while creating the user.");
      } else {
        setErrorMessage(error.message || "Could not create the user.");
      }
    } finally {
      setIsSubmitting(false);
    }

    if (wasCreated) onCreated(name);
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
        <h2 className="mb-4 text-lg font-medium">Create user</h2>
        <form onSubmit={handleCreateUser} className="space-y-5">
          <div className="grid gap-4 sm:grid-cols-2">
            <div className="space-y-1.5">
              <label htmlFor="user-name" className="block text-sm font-medium">
                Name <span aria-hidden="true">*</span>
              </label>
              <input
                id="user-name"
                name="name"
                type="text"
                value={form.name}
                onChange={updateForm("name")}
                required
                disabled={isSubmitting}
                className={INPUT_CLASS_NAME}
              />
            </div>

            <div className="space-y-1.5">
              <label htmlFor="user-email" className="block text-sm font-medium">
                Email <span aria-hidden="true">*</span>
              </label>
              <input
                id="user-email"
                name="email"
                type="email"
                value={form.email}
                onChange={updateForm("email")}
                required
                disabled={isSubmitting}
                className={INPUT_CLASS_NAME}
              />
            </div>

            <div className="space-y-1.5">
              <label htmlFor="user-password" className="block text-sm font-medium">
                Password <span aria-hidden="true">*</span>
              </label>
              <input
                id="user-password"
                name="password"
                type="password"
                minLength={8}
                value={form.password}
                onChange={updateForm("password")}
                required
                disabled={isSubmitting}
                className={INPUT_CLASS_NAME}
              />
            </div>

            <div className="space-y-1.5">
              <label htmlFor="user-role" className="block text-sm font-medium">
                Role
              </label>
              <select
                id="user-role"
                name="role"
                value={form.role}
                onChange={updateForm("role")}
                disabled={isSubmitting || isLoadingRoles}
                className={INPUT_CLASS_NAME}
              >
                {roles.map((role) => (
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
            <Button type="submit" disabled={isSubmitting || isLoadingRoles}>
              {isSubmitting ? "Creating..." : "Create user"}
            </Button>
          </div>
        </form>
      </section>
    </div>
  );
}
