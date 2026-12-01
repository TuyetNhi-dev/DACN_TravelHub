"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { OTP_LENGTH } from "@/components/auth/OtpInput";
import { ApiError } from "@/lib/api-client";
import { confirmPasswordReset, requestPasswordReset } from "@/services/auth";

/** Login page shows "Đã đặt mật khẩu mới thành công" when it gets this query. */
export const RESET_DONE_PATH = "/dang-nhap?reset=1";

type Step = { kind: "email" } | { kind: "code"; email: string; message: string };

const failureText = (failure: unknown) =>
  failure instanceof ApiError ? failure.message : "Không thể kết nối. Vui lòng thử lại.";

function passwordsOf(form: HTMLFormElement) {
  const data = new FormData(form);
  return {
    newPassword: String(data.get("newPassword") ?? ""), confirmPassword: String(data.get("confirmPassword") ?? ""),
  };
}

/** Instant checks before the request; the server checks the code and the password rules again. */
function resetIssue(code: string, newPassword: string, confirmPassword: string): string | null {
  if (code.length !== OTP_LENGTH) return "Vui lòng nhập đủ mã gồm 6 chữ số.";
  if (newPassword !== confirmPassword) return "Mật khẩu xác nhận không khớp.";
  return null;
}

/** "Quên mật khẩu": email → 6-digit code + new password → back to the login page. */
export function useForgotPassword() {
  const router = useRouter();
  const [step, setStep] = useState<Step>({ kind: "email" });
  const [code, setCode] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setError("");
    try {
      await action();
    } catch (failure) {
      setError(failureText(failure));
    } finally {
      setBusy(false);
    }
  }

  function requestCode(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const email = String(new FormData(event.currentTarget).get("email") ?? "").trim();
    void run(async () => setStep({ kind: "code", email, message: await requestPasswordReset(email) }));
  }

  function resetPassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (step.kind !== "code") return;
    const { newPassword, confirmPassword } = passwordsOf(event.currentTarget);
    const issue = resetIssue(code, newPassword, confirmPassword);
    if (issue) { setError(issue); return; }
    void run(async () => {
      await confirmPasswordReset({ email: step.email, code, newPassword, confirmPassword });
      router.replace(RESET_DONE_PATH);
    });
  }

  function changeEmail() {
    setStep({ kind: "email" });
    setCode("");
    setError("");
  }

  return { step, code, setCode, busy, error, requestCode, resetPassword, changeEmail };
}
