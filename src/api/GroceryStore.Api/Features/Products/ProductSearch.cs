using GroceryStore.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Api.Features.Products;

public static class ProductSearch
{
    /// <summary>
    /// Id sản phẩm còn hiệu lực (is_live) của cửa hàng có tên (không dấu, không phân biệt hoa/thường), code hoặc barcode chứa chuỗi tìm (02 mục 3.2, UC-14).
    /// Dùng đúng biểu thức của chỉ mục trigram nên Postgres dùng được ix_products_name_trgm.
    /// </summary>
    public static async Task<List<long>> IdsAsync(AppDbContext db, long storeId, string search, CancellationToken ct, bool liveOnly = true)
    {
        var q = search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        return await db.Database.SqlQuery<long>($"""
            select id as "Value" from products
            where store_id = {storeId} and (is_live or not {liveOnly})
              and (f_unaccent(lower(name)) like '%' || f_unaccent(lower({q})) || '%' escape '\'
                   or upper(code) like '%' || upper({q}) || '%' escape '\'
                   or upper(barcode) like '%' || upper({q}) || '%' escape '\')
            """).ToListAsync(ct);
    }
}
