import { CommonModule } from '@angular/common';
import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';

export interface ConfirmDialogData {
  title: string;
  message: string;
  confirmText?: string;
  cancelText?: string;
  isDestructive?: boolean;
}

@Component({
  selector: 'app-confirm-dialog',
  standalone: true,
  imports: [CommonModule, MatDialogModule, MatButtonModule, MatIconModule],
  template: `
    <h2 mat-dialog-title class="dlg-title">
      <mat-icon [class.warn]="data.isDestructive">{{
        data.isDestructive ? 'warning_amber' : 'help_outline'
      }}</mat-icon>
      {{ data.title }}
    </h2>
    <mat-dialog-content>
      <p class="dlg-msg">{{ data.message }}</p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button (click)="dialogRef.close(false)">{{ data.cancelText || 'Cancel' }}</button>
      <button
        mat-flat-button
        [color]="data.isDestructive ? 'warn' : 'primary'"
        (click)="dialogRef.close(true)"
      >
        {{ data.confirmText || 'Confirm' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: [
    `
      .dlg-title {
        display: flex;
        align-items: center;
        gap: 10px;
        font-weight: 700;
      }
      .dlg-title mat-icon.warn {
        color: #dc2626;
      }
      .dlg-msg {
        margin: 8px 0 0;
        color: #475569;
        line-height: 1.5;
        font-size: 14px;
      }
    `
  ]
})
export class ConfirmDialogComponent {
  readonly dialogRef = inject(MatDialogRef<ConfirmDialogComponent>);
  readonly data = inject<ConfirmDialogData>(MAT_DIALOG_DATA);
}
