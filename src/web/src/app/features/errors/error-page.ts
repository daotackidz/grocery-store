import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';

@Component({
  selector: 'app-error-page',
  imports: [RouterLink, ButtonModule],
  template: `
    <div class="empty" style="min-height: 60vh; justify-content: center">
      <i class="pi {{ icon }}" aria-hidden="true"></i>
      <h1>{{ title }}</h1>
      <p style="margin: 0">{{ hint }}</p>
      <p-button label="Về trang chính" icon="pi pi-home" routerLink="/" />
    </div>
  `,
})
export class ErrorPage {
  private forbidden = inject(ActivatedRoute).snapshot.data['kind'] === '403';
  icon = this.forbidden ? 'pi-lock' : 'pi-search';
  title = this.forbidden ? 'Bạn không có quyền truy cập trang này' : 'Không tìm thấy trang';
  hint = this.forbidden ? 'Liên hệ quản trị viên nếu bạn cần quyền này.' : 'Đường dẫn không tồn tại hoặc đã bị xóa.';
}
