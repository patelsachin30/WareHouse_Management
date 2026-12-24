import { CommonModule } from '@angular/common';
import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

export interface ReasonDialogData {
  title: string;
  message?: string;
  label?: string;
  placeholder?: string;
  confirmText?: string;
  cancelText?: string;
  minLength?: number;
  required?: boolean;
  defaultValue?: string;
}

@Component({
  selector: 'app-reason-dialog',
  standalone: true,
  imports: [CommonModule, FormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>
      @if (data.message) {
        <p style="margin: 0 0 12px; color: #475569; font-size: 13.5px;">{{ data.message }}</p>
      }
      <mat-form-field appearance="outline" style="width: 100%; min-width: 320px;">
        <mat-label>{{ data.label || 'Remarks / Reason' }}</mat-label>
        <textarea
          matInput
          rows="3"
          [(ngModel)]="value"
          [placeholder]="data.placeholder || 'Enter details...'"
          maxlength="500"
        ></textarea>
        @if (showError) {
          <mat-error>{{ errorMessage }}</mat-error>
        }
      </mat-form-field>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button (click)="cancel()">{{ data.cancelText || 'Cancel' }}</button>
      <button mat-flat-button color="primary" (click)="confirm()">{{ data.confirmText || 'Confirm' }}</button>
    </mat-dialog-actions>
  `
})
export class ReasonDialogComponent {
  readonly data = inject<ReasonDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject(MatDialogRef<ReasonDialogComponent, string | null>);

  value = this.data.defaultValue ?? '';
  showError = false;
  errorMessage = '';

  cancel(): void {
    this.dialogRef.close(null);
  }

  confirm(): void {
    const trimmed = this.value.trim();
    const required = this.data.required ?? true;
    const minLen = this.data.minLength ?? 0;

    if (required && !trimmed) {
      this.showError = true;
      this.errorMessage = 'This field is required.';
      return;
    }
    if (trimmed && minLen > 0 && trimmed.length < minLen) {
      this.showError = true;
      this.errorMessage = `Please enter at least ${minLen} characters.`;
      return;
    }
    this.dialogRef.close(trimmed);
  }
}
