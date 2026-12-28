# Quản trị doanh thu cho lịch khởi hành tour: Littlewood và EMSR-b

> Toàn bộ dữ liệu ở đây là **mô phỏng**. Lịch sử đặt chỗ ở `saihanh_public` do migration 031 sinh ra, và dự báo
> được học từ lịch sử đó. Tỉ lệ nhu cầu giữa các hạng giá là **giả định**. Kết quả chỉ nói về phương pháp, không
> phải doanh thu thật của doanh nghiệp.

## 1. Câu hỏi nghiên cứu

Mỗi lịch khởi hành có số chỗ cố định. Khách giá thấp thường đặt sớm, khách giá cao đặt muộn. Nếu bán ai đến trước
được nấy, ghế có thể hết trước khi khách giá cao tới.

**Câu hỏi:** nên giữ lại bao nhiêu chỗ cho hạng giá cao để doanh thu kỳ vọng lớn nhất? Lợi ích đó còn lại bao nhiêu
khi dự báo sai, hoặc khi khách không đến theo thứ tự thấp trước, cao sau?

## 2. Giả định

| Giả định | Giá trị | Nguồn |
|---|---|---|
| Hạng giá | Tiêu chuẩn 100%, Ưu đãi 85%, Siêu tiết kiệm 70% giá tour | `RevenueManagementOptions` (đổi được trong cấu hình) |
| Tỉ lệ nhu cầu theo hạng | 30% / 40% / 30% | **Giả định**: lịch sử không ghi hạng giá |
| Nhu cầu tổng còn lại | μ = dự báo pickup − số khách đã trả tiền | `departure_forecasts`, đợt fc-1..3 |
| Độ lệch chuẩn tổng | σ = (cận 90% − cận 10%) / (2 × 1,2816) | Khoảng dự báo 10–90% |
| Nhu cầu từng hạng | N(μ·sᵢ, σ·√sᵢ), các hạng độc lập | Tổng vẫn giữ đúng σ của dự báo |
| Khách | Mỗi khách một chỗ, không đổi hạng khi hạng rẻ đóng | Giả định chuẩn của EMSR-b |

## 3. Phương pháp

**Littlewood (1972)**, cho 2 hạng giá p₁ > p₂. Giữ y\* chỗ cho hạng 1 sao cho

  P(D₁ > y\*) = p₂ / p₁  ⇒  y\* = μ₁ + σ₁ · Φ⁻¹(1 − p₂/p₁)

Hạng 2 được bán tối đa C − y\* chỗ.

**EMSR-b** (Belobaba 1989, 1992), cho n hạng xếp từ đắt đến rẻ. Với mỗi j = 1..n−1, gộp các hạng 1..j thành một
hạng:

- μ̄ⱼ = Σμᵢ, σ̄ⱼ = √Σσᵢ²
- giá bình quân theo nhu cầu p̄ⱼ = Σpᵢμᵢ / Σμᵢ
- mức giữ chỗ lồng nhau yⱼ = μ̄ⱼ + σ̄ⱼ · Φ⁻¹(1 − pⱼ₊₁ / p̄ⱼ)
- giới hạn bán của hạng j+1 là C − yⱼ

**Làm tròn:** yⱼ được làm tròn tới ghế gần nhất (nửa thì làm tròn lên), rồi kẹp trong [0, số chỗ còn lại]. Nhu cầu
là số khách nguyên, nên ghế thứ y đáng giữ khi p₁·P(D ≥ y) ≥ p₂. Hiệu chỉnh liên tục P(D ≥ y) ≈ P(X > y − 0,5)
cho đúng ghế nguyên gần y\* nhất. Sau làm tròn, mức giữ được ép không giảm: y₁ ≤ y₂ ≤ …

**Bán lồng nhau (standard nesting):** khách hạng j được bán khi số ghế còn lại lớn hơn y_{j−1}. Quy tắc này áp
dụng với mọi thứ tự đến.

**Ca biên:**

- σ = 0: giữ đúng μ.
- Nhu cầu bằng 0: giữ 0 chỗ.
- Chỉ 1 hạng: không giữ chỗ.
- Giá bằng nhau: không giữ chỗ.
- Hết chỗ: không nhận khách nào.

**Kiểm chứng:** `RevenueManagementTests`, 21 test, gồm:

- Ví dụ tính tay: D ~ N(40, 10), tỉ lệ giá 0,7, y\* = 40 − 0,524 × 10 = 34,76, làm tròn thành 35.
- EMSR-b với 2 hạng trùng khớp Littlewood.
- Ví dụ trong Talluri & van Ryzin (2004, §2.2.4). Giá 1050/950/699/520, nhu cầu N(17,3; 5,8), N(45,1; 15,0),
  N(39,6; 13,2), N(34,0; 11,3). Sách cho y = 9,7 / 53,3 / 96,8. Code ra đúng các số này tới một chữ số thập phân.

## 4. Thiết lập thực nghiệm

**4 chính sách**, dùng cùng một dãy nhu cầu trong mỗi lần lặp (số ngẫu nhiên chung, nên các so sánh là theo cặp):

1. **FCFS:** không giữ chỗ.
2. **Littlewood:** chỉ dùng 2 hạng cao nhất, giữ y₁ chỗ cho hạng 1 trước mọi hạng khác.
3. **EMSR-b:** giới hạn bán lồng nhau cho cả 3 hạng.
4. **Biết trước (hindsight):** biết nhu cầu thật, lấp hạng đắt trước. Đây là cận trên.

**Mỗi lần lặp:**

- Nhu cầu mỗi hạng là max(0, round(N(μᵢ, k·σᵢ))). Chính sách lập kế hoạch với σᵢ của dự báo, còn nhu cầu thật có
  độ lệch k·σᵢ.
- Hai thứ tự khách đến:
  - **Thấp trước, cao sau:** giả định chuẩn trong tài liệu.
  - **Xen kẽ:** khách đến theo thứ tự ngẫu nhiên, để kiểm tra độ bền.
- 10.000 lần lặp mỗi kịch bản, seed cố định 20 261 228 + số thứ tự kịch bản. Chạy lại ra đúng cùng một CSV (đã
  kiểm tra bằng `cmp`).

**Kịch bản:**

- **4 lịch thật.** Lấy từ dự báo pickup ngày 28/12/2026 ở `saihanh_public`, chỉ đọc DB, chọn theo tỉ lệ nhu cầu so
  với chỗ còn lại. Không lịch nào có dự báo vượt số chỗ.

  | Lịch | Chỗ còn | μ | σ | Giá tour |
  |---|---:|---:|---:|---:|
  | SH-MB-013 #384 | 35 | 11,45 | 3,51 | 2.390.000 đ |
  | SH-MB-008 #341 | 40 | 21,48 | 5,46 | 2.790.000 đ |
  | SEA001 #201 | 16 | 14,38 | 1,95 | 6.900.000 đ |
  | SH-MT-016 #873 | 18 | 16,81 | 2,73 | 2.390.000 đ |

- **Tổng hợp (base):** 100 chỗ, giá 5.000.000 đ, nhu cầu 120 khách (1,2 lần số chỗ), hệ số biến thiên 0,3.
- **Độ nhạy quanh base**, đổi từng yếu tố một:
  - Tỉ lệ giá thấp / giá cao từ 0,5 đến 0,9. Hạng giữa nằm ở giữa hai hạng kia.
  - Mức nhu cầu: 0,6 / 1,0 / 1,4 lần số chỗ.
  - Sai số dự báo: k = 0,5 / 1 / 2.

**Chỉ số** (đều kèm khoảng tin cậy 95%, KTC = 1,96·s/√n):

- doanh thu trung bình;
- % tăng so với FCFS;
- % so với cận trên;
- tỉ lệ lấp đầy;
- số khách hạng cao bị từ chối (spill).

**Chạy lại:**

```bash
cd backend
SAIHANH_RM_EXPERIMENT=1 Database__Name=saihanh_public dotnet test --filter RevenueExperimentRun
python3 ../docs/research/rm-plots.py   # cần matplotlib
```

Kết quả đầy đủ (128 dòng): [rm-results.csv](rm-results.csv).

## 5. Kết quả

### 5.1. Kịch bản tổng hợp (base), khách đến thấp trước, cao sau

| Chính sách | Mức giữ chỗ | Doanh thu TB (triệu đ) | Tăng so với FCFS | % so với biết trước | Lấp đầy | Spill hạng cao |
|---|---|---:|---:|---:|---:|---:|
| FCFS | — | 383,58 ± 1,08 | — | 92,44% | 93,9% | 21,0 |
| Littlewood | 16 | 385,60 ± 1,11 | +0,53% ± 0,06 | 92,93% | 93,3% | 15,3 |
| **EMSR-b** | 16 / 62 | **388,08 ± 1,18** | **+1,17% ± 0,10** | 93,53% | 92,5% | 14,1 |
| Biết trước | — | 414,94 ± 1,34 | +8,18% ± 0,15 | 100% | 93,9% | 0,0 |

Cùng kịch bản nhưng khách đến **xen kẽ**:

| Chính sách | Doanh thu TB (triệu đ) | Tăng so với FCFS | % so với biết trước |
|---|---:|---:|---:|
| FCFS | 398,40 | — | 96,18% |
| Littlewood | 389,72 | −2,18% ± 0,10 | 94,09% |
| EMSR-b | 375,15 | −5,84% ± 0,18 | 90,57% |

### 5.2. Bốn lịch thật: % tăng của EMSR-b so với FCFS

| Lịch | Nhu cầu / chỗ | Thấp trước, cao sau | Xen kẽ |
|---|---:|---:|---:|
| SH-MB-013 #384 | 0,33 | 0,00% | 0,00% |
| SH-MB-008 #341 | 0,54 | 0,00% | −0,38% ± 0,03 |
| SEA001 #201 | 0,90 | +0,02% ± 0,01 | −12,66% ± 0,12 |
| SH-MT-016 #873 | 0,93 | +0,07% ± 0,01 | −11,58% ± 0,12 |

![Doanh thu theo chính sách](rm-revenue-by-policy.png)

### 5.3. Độ nhạy: % tăng so với FCFS, khách đến thấp trước, cao sau

| Tỉ lệ giá thấp / cao | 0,5 | 0,6 | 0,7 | 0,8 | 0,9 |
|---|---:|---:|---:|---:|---:|
| Littlewood | +1,89% | +1,07% | +0,52% | +0,18% | +0,00% |
| EMSR-b | **+5,25%** | +2,76% | +1,22% | +0,41% | +0,02% |

| Nhu cầu / chỗ | 0,6 | 1,0 | 1,4 |
|---|---:|---:|---:|
| Littlewood | 0,00% | +0,20% | +0,89% |
| EMSR-b | 0,00% | +0,27% | **+2,92%** |

| Sai số dự báo (σ thật / σ dự báo) | 0,5 | 1 | 2 |
|---|---:|---:|---:|
| Littlewood | +0,87% | +0,50% | −0,65% ± 0,12 |
| EMSR-b | +1,44% | +1,17% | −0,16% ± 0,21 (không khác 0) |

Khi khách đến xen kẽ, EMSR-b thua FCFS ở **mọi** ô của độ nhạy, từ −1,3% đến −6,9%.

![% tăng theo tỉ lệ giá](rm-uplift-by-price-ratio.png)
![% tăng theo mức nhu cầu](rm-uplift-by-demand.png)

## 6. Nhận xét

1. **EMSR-b có lợi khi đủ ba điều kiện:**
   - nhu cầu vượt số chỗ;
   - giá chênh nhiều giữa các hạng;
   - khách giá thấp thật sự đến trước.

   Ở kịch bản base, EMSR-b thu hẹp khoảng cách tới cận trên từ 7,6 xuống 6,5 điểm %. Khi giá thấp chỉ bằng một nửa,
   doanh thu tăng 5,3%. EMSR-b luôn hơn Littlewood, vì Littlewood bỏ qua hạng giữa.
2. **Nhu cầu thấp thì giữ chỗ vô ích.**
   - Với nhu cầu bằng 0,6 lần số chỗ, ba chính sách cho cùng doanh thu.
   - Bốn lịch thật đều có dự báo dưới số chỗ (0,33–0,93). Ở thứ tự chuẩn, lợi ích tối đa chỉ 0,07%.
   - Với dữ liệu hiện tại, áp EMSR-b gần như không đổi doanh thu.
3. **Mức giữ chỗ cố định không bền khi khách đến xen kẽ.** Đây là kết quả âm quan trọng nhất.
   - Mức yⱼ được tính cho toàn bộ nhu cầu hạng cao, kể cả phần đã đến và đã mua.
   - Khi khách hạng cao mua sớm, ghế vẫn bị giữ cho nhóm khách hạng cao còn lại, mà nhóm đó có thể không tới. Khách
     hạng thấp bị từ chối, và ghế bỏ trống: lấp đầy của base giảm từ 93,7% xuống 84,1%.
   - Thiệt hại nặng nhất ở lịch nhỏ, sát số chỗ: #201 và #873 mất khoảng 12%.
   - Cách khắc phục chuẩn là tính lại mức giữ chỗ trên nhu cầu **còn lại** mỗi khi có dữ liệu mới, ví dụ mỗi đêm
     cùng lúc chạy dự báo. Hoặc dùng quy hoạch động / bid price (Talluri & van Ryzin 2004, ch. 2–3). Thực nghiệm này
     chưa làm việc đó.
4. **Dự báo sai nhiều thì lợi ích biến mất.** Khi σ thật gấp đôi σ dự báo, EMSR-b không còn khác FCFS, còn
   Littlewood thua 0,65%. Chất lượng dự báo quyết định chính sách có đáng dùng hay không.
5. **Khoảng tin cậy hẹp, nhưng chỉ nói về mô phỏng.** Hai kịch bản có cùng cấu hình nhưng khác seed (base và tỉ lệ
   giá 0,7) cho +1,17% và +1,22%, nằm trong KTC của nhau. Con số đáng tin cho mô hình, không phải cho thị trường thật.

**Gợi ý cho Lượt B (API / giao diện):**

- Chỉ đề xuất giữ chỗ khi nhu cầu dự báo gần hoặc vượt số chỗ còn lại.
- Tính lại mức giữ trên nhu cầu còn lại mỗi đêm.
- Hiển thị mức giữ như gợi ý cho quản lý, không tự khóa hạng giá.

## 7. Hạn chế

- **Dữ liệu mô phỏng.** Mọi dự báo trong `saihanh_public` học từ lịch sử mô phỏng (`trained_on_simulated` = 1).
  Tỉ lệ hạng 30/40/30 là giả định.
- **Dự báo bị kẹp ở số chỗ.** `predicted`, `low`, `high` không vượt capacity, nên nhu cầu thật có thể bị đánh giá
  thấp. Với #201 và #873, σ suy từ khoảng 10–90% bị thu hẹp.
- **Nhu cầu độc lập, phân phối chuẩn, không đổi hạng.** Thực tế khách hạng cao sẽ mua hạng rẻ nếu hạng đó còn mở.
  Hiện tượng này (buy-down, spiral-down) làm lợi ích thật nhỏ hơn.
- **Mỗi khách một chỗ.** Đơn nhóm nhiều khách chưa được mô hình.
- **Chính sách tĩnh.** Mức giữ chỉ tính một lần khi mở bán, không tối ưu lại theo thời gian.
- **KTC của %** coi trung bình của FCFS hay của cận trên là cố định. Với 10.000 lần lặp, sai số của chính trung bình
  đó nhỏ hơn nhiều so với sai số của hiệu số.

## 8. Tài liệu tham khảo

- Littlewood, K. (1972). Forecasting and control of passenger bookings. *AGIFORS Symposium Proceedings* 12,
  95–117. Đăng lại trong *Journal of Revenue and Pricing Management* 4(2), 2005, 111–123.
- Belobaba, P. P. (1989). Application of a probabilistic decision model to airline seat inventory control.
  *Operations Research* 37(2), 183–197. Bài này đề xuất EMSR.
- Belobaba, P. P. (1992). Optimal vs. heuristic methods for nested seat allocation. *AGIFORS Reservations Control
  Study Group*. Bài này đề xuất EMSR-b.
- Talluri, K. T., & van Ryzin, G. J. (2004). *The Theory and Practice of Revenue Management*. Kluwer / Springer,
  ch. 2. Ví dụ dùng để kiểm chứng nằm ở §2.2.4.
- Weatherford, L. R., & Kimes, S. E. (2003). A comparison of forecasting methods for hotel revenue management.
  *International Journal of Forecasting* 19(3), 401–415. Đây là nguồn của mô hình pickup.
- Acklam, P. J. (2003). An algorithm for computing the inverse normal cumulative distribution function. Hàm Φ⁻¹
  trong code dùng thuật toán này.
