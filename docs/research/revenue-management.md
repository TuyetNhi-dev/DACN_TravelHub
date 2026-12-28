# Quản trị doanh thu cho lịch khởi hành tour: Littlewood và EMSR-b

> Toàn bộ dữ liệu ở đây là **mô phỏng**. Lịch sử đặt chỗ ở `saihanh_public` do migration 031 sinh ra, và dự báo
> được học từ lịch sử đó. Tỉ lệ nhu cầu giữa các hạng giá và đường cong khách đến là **giả định**. Kết quả chỉ nói
> về phương pháp, không phải doanh thu thật của doanh nghiệp.

## 1. Câu hỏi nghiên cứu

Mỗi lịch khởi hành có số chỗ cố định. Khách giá thấp thường đặt sớm, khách giá cao đặt muộn. Nếu bán ai đến trước
được nấy, ghế có thể hết trước khi khách giá cao tới.

**Câu hỏi:**

- Nên giữ lại bao nhiêu chỗ cho hạng giá cao để doanh thu kỳ vọng lớn nhất?
- Lợi ích đó còn lại bao nhiêu khi dự báo sai, hoặc khi khách không đến theo thứ tự thấp trước, cao sau?
- Tính lại mức giữ chỗ trong lúc bán có cứu được tình huống đó không?

## 2. Giả định

| Giả định | Giá trị | Nguồn |
|---|---|---|
| Hạng giá | Tiêu chuẩn 100%, Ưu đãi 85%, Siêu tiết kiệm 70% giá tour | `RevenueManagementOptions` (đổi được trong cấu hình) |
| Tỉ lệ nhu cầu theo hạng | 30% / 40% / 30% | **Giả định**: lịch sử không ghi hạng giá |
| Nhu cầu tổng còn lại | μ = dự báo pickup − số khách đã trả tiền | `departure_forecasts`, đợt fc-1..3 |
| Độ lệch chuẩn tổng | σ = (cận 90% − cận 10%) / (2 × 1,2816) | Khoảng dự báo 10–90% |
| Nhu cầu từng hạng | N(μ·sᵢ, σ·√sᵢ), các hạng độc lập | Tổng vẫn giữ đúng σ của dự báo |
| Khách | Mỗi khách một chỗ, không đổi hạng khi hạng rẻ đóng | Giả định chuẩn của EMSR-b |
| Thời gian mở bán | Chuẩn hóa về [0, 1) | — |
| Đến **thấp trước, cao sau** | Mỗi hạng đến đều trong một đoạn riêng: rẻ nhất [0, ⅓), giữa [⅓, ⅔), đắt nhất [⅔, 1) | **Giả định** chuẩn trong tài liệu |
| Đến **xen kẽ** | Mọi hạng đến đều suốt [0, 1) | **Giả định** để kiểm tra độ bền |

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

**EMSR-b tính lại.** Chia thời gian bán thành K mốc tₖ = k/K (mặc định K = 10, mỗi mốc như một đêm chạy dự báo).
Khi khách đầu tiên sau một mốc tới, kế hoạch được tính lại bằng EMSR-b với:

- **số chỗ còn lại;**
- **nhu cầu còn lại từng hạng:** μ′ᵢ = max(0, μᵢ − số khách hạng i đã đến), tính cả khách bị từ chối;
- **độ lệch còn lại:** σ′ᵢ = σᵢ·√(μ′ᵢ/μᵢ). Phương sai co theo nhu cầu còn lại, giống cách chia hạng ở mục 2.

Dự báo tổng μᵢ không được cập nhật giữa kỳ. Chỉ phần đã đến được trừ đi. Với K = 1, mốc duy nhất là lúc mở bán,
khi chưa ai đến, nên chính sách này **trùng hệt** EMSR-b tĩnh. Test kiểm tra điều đó từng lần lặp.

**Làm tròn:** yⱼ được làm tròn tới ghế gần nhất (nửa thì làm tròn lên), rồi kẹp trong [0, số chỗ còn lại]. Nhu cầu
là số khách nguyên, nên ghế thứ y đáng giữ khi p₁·P(D ≥ y) ≥ p₂. Hiệu chỉnh liên tục P(D ≥ y) ≈ P(X > y − 0,5)
cho đúng ghế nguyên gần y\* nhất. Sau làm tròn, mức giữ được ép không giảm: y₁ ≤ y₂ ≤ …

**Bán lồng nhau (standard nesting):** khách hạng j được bán khi số ghế còn lại lớn hơn y_{j−1}.

**Ca biên:**

- σ = 0: giữ đúng μ.
- Nhu cầu bằng 0: giữ 0 chỗ.
- Chỉ 1 hạng: không giữ chỗ.
- Giá bằng nhau: không giữ chỗ.
- Hết chỗ: không nhận khách nào.

**Kiểm chứng:**

- `RevenueManagementTests` có 21 test. Gồm:
  - Ví dụ tính tay: D ~ N(40, 10), tỉ lệ giá 0,7, y\* = 40 − 0,524 × 10 = 34,76, làm tròn thành 35.
  - EMSR-b với 2 hạng trùng khớp Littlewood.
  - Ví dụ trong Talluri & van Ryzin (2004, §2.2.4). Giá 1050/950/699/520, nhu cầu N(17,3; 5,8), N(45,1; 15,0),
    N(39,6; 13,2), N(34,0; 11,3). Sách cho y = 9,7 / 53,3 / 96,8. Code ra đúng các số này tới một chữ số thập phân.
- `RevenueSimulationTests` có 9 test. Gồm:
  - Cùng seed cho cùng kết quả.
  - Cận trên biết trước lớn hơn hoặc bằng mọi chính sách, từng lần lặp.
  - K = 1 trùng EMSR-b tĩnh.
  - Một ví dụ nhỏ cho thấy tính lại nhả ghế đã giữ cho khách hạng cao, khi họ đã đến.

### Nhu cầu chưa kẹp

EMSR-b cần **nhu cầu chưa kẹp** (unconstrained demand): số khách sẽ đặt nếu không giới hạn chỗ. Nó không dùng số
khách tối đa mà lịch chứa được.

- Mô hình pickup cho ra nhu cầu = số đã trả + pickup trung bình, chỉ kẹp dưới bằng số đã trả.
- Hệ thống lưu hai giá trị riêng trong `departure_forecasts` (migration 034):
  - `demand` (khoảng 10–90%: `demand_low`–`demand_high`) cho phân bổ chỗ theo hạng;
  - `predicted` = min(nhu cầu, số chỗ) cho cột "Dự báo", biểu đồ và cảnh báo thiếu khách.
- Nếu dùng số đã kẹp, một lịch có cầu vượt cung sẽ trông như vừa đủ chỗ, và EMSR-b giữ quá ít chỗ cho hạng cao.
- Ví dụ trên dữ liệu demo:
  - Lịch 12 chỗ có nhu cầu khoảng 21,5 khách (15–29). Số khách dự kiến là 12. Hạng Siêu tiết kiệm bị giữ trọn 12
    chỗ, nên đóng.
  - Nếu dùng số đã kẹp (12, khoảng 5–12), mức giữ chỗ thấp hơn và hạng rẻ vẫn bán.
- **Hạn chế:** lịch sử là số khách đã bán, nên cũng bị kẹp bởi số chỗ của các lịch cũ (dữ liệu bị kiểm duyệt,
  censored). Nhu cầu thật của lịch từng bán hết có thể còn cao hơn. Chưa hiệu chỉnh phần này (unconstraining,
  Talluri & van Ryzin 2004, ch. 9).

## 4. Thiết lập thực nghiệm

**5 chính sách**, dùng cùng một dãy khách trong mỗi lần lặp (số ngẫu nhiên chung, nên các so sánh là theo cặp):

1. **FCFS:** không giữ chỗ.
2. **Littlewood:** chỉ dùng 2 hạng cao nhất, giữ y₁ chỗ cho hạng 1 trước mọi hạng khác.
3. **EMSR-b tĩnh:** giới hạn bán lồng nhau cho cả 3 hạng, tính một lần lúc mở bán.
4. **EMSR-b tính lại:** như trên, tính lại ở K mốc.
5. **Biết trước (hindsight):** biết nhu cầu thật, lấp hạng đắt trước. Đây là cận trên.

**Mỗi lần lặp:**

- Nhu cầu mỗi hạng là max(0, round(N(μᵢ, k·σᵢ))). Chính sách lập kế hoạch với σᵢ của dự báo, còn nhu cầu thật có
  độ lệch k·σᵢ.
- Mỗi khách nhận một thời điểm đến theo đường cong ở mục 2. Khách được bán theo thứ tự thời gian.
- 10.000 lần lặp mỗi kịch bản, seed cố định 20 261 228 + số thứ tự kịch bản. Chạy lại ra đúng cùng một CSV.

**Kịch bản:**

- **4 lịch thật.** Lấy từ dự báo pickup ngày 28/12/2026 ở `saihanh_public`, chỉ đọc DB, chọn theo tỉ lệ nhu cầu so
  với chỗ còn lại. Không lịch nào có dự báo vượt số chỗ.

  | Lịch | Chỗ còn | μ | σ | Giá tour |
  |---|---:|---:|---:|---:|
  | SH-MB-013 #384 | 35 | 11,45 | 3,51 | 2.390.000 đ |
  | SH-MB-008 #341 | 40 | 21,48 | 5,46 | 2.790.000 đ |
  | SEA001 #201 | 16 | 14,38 | 1,95 | 6.900.000 đ |
  | SH-MT-016 #873 | 18 | 16,81 | 2,73 | 2.390.000 đ |

- **Tổng hợp (base):** 100 chỗ, giá 5.000.000 đ, nhu cầu 120 khách (1,2 lần số chỗ), hệ số biến thiên 0,3, K = 10.
- **Độ nhạy quanh base**, đổi từng yếu tố một:
  - Tỉ lệ giá thấp / giá cao từ 0,5 đến 0,9. Hạng giữa nằm ở giữa hai hạng kia.
  - Mức nhu cầu: 0,6 / 1,0 / 1,4 lần số chỗ.
  - Sai số dự báo: k = 0,5 / 1 / 2.
  - Số mốc tính lại: K = 1 / 5 / 10 / 30.

  Mỗi kịch bản chạy với cả hai thứ tự đến.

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

Kết quả đầy đủ (200 dòng): [rm-results.csv](rm-results.csv).

## 5. Kết quả

### 5.1. Kịch bản tổng hợp (base), K = 10

Khách đến **thấp trước, cao sau**:

| Chính sách | Mức giữ lúc mở bán | Doanh thu TB (triệu đ) | Tăng so với FCFS | % so với biết trước | Lấp đầy | Spill hạng cao |
|---|---|---:|---:|---:|---:|---:|
| FCFS | — | 384,09 ± 1,01 | — | 92,50% | 94,0% | 20,7 |
| Littlewood | 16 | 386,13 ± 1,04 | +0,53% ± 0,06 | 92,99% | 93,5% | 14,9 |
| **EMSR-b tĩnh** | 16 / 62 | **388,77 ± 1,11** | **+1,22% ± 0,10** | 93,63% | 92,7% | 13,7 |
| EMSR-b tính lại | 16 / 62 | 388,77 ± 1,11 | +1,22% ± 0,10 | 93,63% | 92,7% | 13,7 |
| Biết trước | — | 415,24 ± 1,27 | +8,11% ± 0,15 | 100% | 94,0% | 0,0 |

Khách đến **xen kẽ**:

| Chính sách | Doanh thu TB (triệu đ) | Tăng so với FCFS | % so với biết trước | Lấp đầy | Spill hạng cao |
|---|---:|---:|---:|---:|---:|
| FCFS | 399,18 ± 1,14 | — | 96,21% | 93,9% | 8,0 |
| Littlewood | 389,98 ± 1,19 | −2,31% ± 0,10 | 94,00% | 90,2% | 2,9 |
| EMSR-b tĩnh | 375,20 ± 1,47 | −6,01% ± 0,18 | 90,43% | 84,2% | 1,5 |
| **EMSR-b tính lại** | **394,59 ± 1,27** | **−1,15% ± 0,10** | 95,11% | 91,5% | 6,1 |
| Biết trước | 414,89 ± 1,30 | +3,94% ± 0,07 | 100% | 93,9% | 0,0 |

### 5.2. Bốn lịch thật: % tăng so với FCFS

| Lịch | Nhu cầu / chỗ | Thấp trước: tĩnh = tính lại | Xen kẽ: tĩnh | Xen kẽ: tính lại |
|---|---:|---:|---:|---:|
| SH-MB-013 #384 | 0,33 | 0,00% | 0,00% | 0,00% |
| SH-MB-008 #341 | 0,54 | 0,00% | −0,35% ± 0,03 | 0,00% |
| SEA001 #201 | 0,90 | +0,02% ± 0,01 | −12,64% ± 0,12 | −0,36% ± 0,03 |
| SH-MT-016 #873 | 0,93 | +0,07% ± 0,01 | −11,55% ± 0,12 | −0,47% ± 0,04 |

![Doanh thu theo chính sách](rm-revenue-by-policy.png)

### 5.3. Độ nhạy: % tăng so với FCFS

**Khách đến thấp trước, cao sau.** EMSR-b tính lại cho đúng cùng số với EMSR-b tĩnh ở mọi ô, nên không ghi riêng.

| Tỉ lệ giá thấp / cao | 0,5 | 0,6 | 0,7 | 0,8 | 0,9 |
|---|---:|---:|---:|---:|---:|
| Littlewood | +1,94% | +1,00% | +0,53% | +0,18% | +0,00% |
| EMSR-b | **+5,29%** | +2,59% | +1,20% | +0,34% | +0,03% |

| Nhu cầu / chỗ | 0,6 | 1,0 | 1,4 |
|---|---:|---:|---:|
| Littlewood | 0,00% | +0,22% | +0,95% |
| EMSR-b | 0,00% | +0,32% | **+3,04%** |

| Sai số dự báo (σ thật / σ dự báo) | 0,5 | 1 | 2 |
|---|---:|---:|---:|
| Littlewood | +0,87% | +0,55% | −0,69% ± 0,12 |
| EMSR-b | +1,45% | +1,26% | −0,30% ± 0,21 |

**Khách đến xen kẽ.**

| Tỉ lệ giá thấp / cao | 0,5 | 0,6 | 0,7 | 0,8 | 0,9 |
|---|---:|---:|---:|---:|---:|
| EMSR-b tĩnh | −5,73% | −5,86% | −6,01% | −4,99% | −3,11% |
| EMSR-b tính lại | −0,73% | −1,09% | −1,13% | −0,77% | −0,28% |

| Nhu cầu / chỗ | 0,6 | 1,0 | 1,4 |
|---|---:|---:|---:|
| EMSR-b tĩnh | −1,39% | −6,68% | −4,61% |
| EMSR-b tính lại | 0,00% | −0,56% | −1,28% |

| Sai số dự báo | 0,5 | 1 | 2 |
|---|---:|---:|---:|
| EMSR-b tĩnh | −6,76% | −5,93% | −5,39% |
| EMSR-b tính lại | **+0,16% ± 0,05** | −1,14% | −3,23% |

![% tăng theo tỉ lệ giá](rm-uplift-by-price-ratio.png)
![% tăng theo mức nhu cầu](rm-uplift-by-demand.png)

## 6. Tĩnh và tính lại

Kịch bản tổng hợp base, % tăng so với FCFS theo số mốc tính lại K:

| K | 1 | 5 | 10 | 30 |
|---|---:|---:|---:|---:|
| Thấp trước, cao sau | +1,23% | +1,14% | +1,20% | +1,20% |
| Xen kẽ | −6,07% (= tĩnh) | −1,17% | −1,17% | −1,10% |

Mỗi giá trị K chạy với seed riêng. Ở thứ tự thấp trước, khác biệt giữa các K nằm trong KTC ±0,11. Bản tính lại vẫn
trùng hệt bản tĩnh trong cùng một lần chạy.

![Tĩnh và tính lại](rm-static-vs-reoptimized.png)

**Ở thứ tự thấp trước, cao sau, tính lại không đổi gì.**

- Mức giữ y₁, y₂ chỉ phụ thuộc nhu cầu còn lại của các hạng **đắt hơn**.
- Khi hạng rẻ đang bán, chưa khách đắt nào đến, nên y không đổi. Chỉ số chỗ còn lại giảm, và nó vốn đã được kẹp.
- Khi khách hạng đắt bắt đầu đến, các hạng rẻ đã bán xong.
- Kết quả là doanh thu trùng từng lần lặp với EMSR-b tĩnh.

**Ở thứ tự xen kẽ, tính lại gỡ được phần lớn thiệt hại, nhưng không vượt FCFS.**

- Bản tĩnh giữ ghế cho toàn bộ nhu cầu hạng cao. Phần nhu cầu đó vẫn bị tính kể cả khi khách đã đến và đã mua.
- Bản tính lại trừ phần đã đến và nhả ghế dần, nên gỡ được từ 80% khoảng thua trở lên:
  - base: từ −6,0% lên −1,15%;
  - #201: từ −12,6% lên −0,4%.
- Chỉ cần K ≈ 5. K = 10 hay 30 không tốt hơn rõ rệt.
- Nhưng ngay cả bản tính lại vẫn kém FCFS từ 0% đến 1,3%. Ngoại lệ duy nhất là khi dự báo chính xác hơn giả định
  (k = 0,5): +0,16%.

**Vì sao vẫn thua FCFS?** Khi khách xen kẽ, FCFS vốn đã đạt 96% cận trên. Khách hạng cao đến rải rác, nên phần lớn
gặp lúc còn ghế. Khoảng còn có thể cải thiện chỉ khoảng 4%.

Quy tắc Littlewood/EMSR-b được xây cho giả định "đóng hạng rẻ thì ghế đó chỉ còn chờ khách đắt". Khi khách rẻ và
khách đắt cùng đến suốt kỳ, mỗi ghế giữ lại phải đổi bằng một khách rẻ bị từ chối ngay. Nếu khách đắt không tới đủ,
ghế đó trống: lấp đầy giảm từ 93,9% xuống 91,5%.

Mô hình đúng cho khách đến đồng thời là quy hoạch động theo thời gian (Lee & Hersh 1993) hoặc giá chặn (bid
price). Thực nghiệm này không làm hai mô hình đó.

**Kết luận phần này:**

- Nếu triển khai, **phải tính lại** mức giữ chỗ trên nhu cầu còn lại. Bản tĩnh có thể mất tới 12% doanh thu một
  lịch.
- Kể cả khi tính lại, EMSR-b chỉ đáng dùng khi có bằng chứng khách giá thấp thật sự đặt sớm hơn khách giá cao.
  Dữ liệu hiện tại chưa ghi hạng giá, nên chưa kiểm chứng được điều này.

## 7. Nhận xét chung

1. **EMSR-b có lợi khi đủ ba điều kiện:**
   - nhu cầu vượt số chỗ;
   - giá chênh nhiều giữa các hạng;
   - khách giá thấp đến trước.

   Khi đủ ba điều kiện, doanh thu tăng +1,2% ở base, +5,3% khi giá thấp chỉ bằng nửa giá cao, và +3,0% khi nhu cầu
   bằng 1,4 lần số chỗ. EMSR-b luôn hơn Littlewood, vì Littlewood bỏ qua hạng giữa.
2. **Nhu cầu thấp thì giữ chỗ vô ích.** Bốn lịch thật đều có dự báo dưới số chỗ (0,33–0,93). Lợi ích tối đa chỉ
   0,07%.
3. **Thứ tự khách đến quyết định dấu của kết quả.** Bản tĩnh thua FCFS ở mọi kịch bản xen kẽ. Bản tính lại thua
   ít, nhưng vẫn thua (mục 6).
4. **Dự báo sai nhiều thì lợi ích biến mất.** Khi σ thật gấp đôi σ dự báo:
   - EMSR-b thua 0,3% ở thứ tự chuẩn;
   - bản tính lại thua 3,2% khi khách đến xen kẽ.
5. **Khoảng tin cậy hẹp, nhưng chỉ nói về mô phỏng.** Bốn kịch bản có cùng cấu hình base nhưng khác seed cho
   +1,20% đến +1,26%, nằm trong KTC của nhau.

**Gợi ý cho Lượt B (API / giao diện):**

- Chỉ đề xuất giữ chỗ khi nhu cầu dự báo gần hoặc vượt số chỗ còn lại.
- Tính lại mỗi đêm trên nhu cầu còn lại.
- Hiển thị mức giữ như gợi ý cho quản lý, không tự khóa hạng giá.
- Ghi hạng giá vào đơn để sau này đo được thứ tự đến thật.

## 8. Hạn chế

- **Dữ liệu mô phỏng.** Mọi dự báo trong `saihanh_public` học từ lịch sử mô phỏng (`trained_on_simulated` = 1).
  Tỉ lệ hạng 30/40/30 và hai đường cong khách đến là giả định.
- **Thực nghiệm dùng dự báo đã kẹp.** Mô phỏng ở mục 4–6 lấy `predicted`, `low`, `high` (không vượt capacity),
  nên nhu cầu của #201 và #873 bị đánh giá thấp. Hệ thống từ migration 034 dùng nhu cầu chưa kẹp (mục "Nhu cầu chưa
  kẹp"); thực nghiệm chưa chạy lại với giá trị này.
- **Nhu cầu độc lập, phân phối chuẩn, không đổi hạng.** Thực tế khách hạng cao sẽ mua hạng rẻ nếu hạng đó còn mở.
  Hiện tượng này (buy-down, spiral-down) làm lợi ích thật nhỏ hơn.
- **Mỗi khách một chỗ.** Đơn nhóm nhiều khách chưa được mô hình.
- **Tính lại đơn giản.** Chỉ trừ phần đã đến khỏi dự báo cố định. Không cập nhật dự báo theo tốc độ đặt thực tế
  (pickup), và không dùng quy hoạch động hay bid price.
- **KTC của %** coi trung bình của FCFS hay của cận trên là cố định. Với 10.000 lần lặp, sai số của chính trung bình
  đó nhỏ hơn nhiều so với sai số của hiệu số.

## 9. Tài liệu tham khảo

- Littlewood, K. (1972). Forecasting and control of passenger bookings. *AGIFORS Symposium Proceedings* 12,
  95–117. Đăng lại trong *Journal of Revenue and Pricing Management* 4(2), 2005, 111–123.
- Belobaba, P. P. (1989). Application of a probabilistic decision model to airline seat inventory control.
  *Operations Research* 37(2), 183–197. Bài này đề xuất EMSR.
- Belobaba, P. P. (1992). Optimal vs. heuristic methods for nested seat allocation. *AGIFORS Reservations Control
  Study Group*. Bài này đề xuất EMSR-b.
- Lee, T. C., & Hersh, M. (1993). A model for dynamic airline seat inventory control with multiple seat bookings.
  *Transportation Science* 27(3), 252–265.
- Talluri, K. T., & van Ryzin, G. J. (2004). *The Theory and Practice of Revenue Management*. Kluwer / Springer,
  ch. 2. Ví dụ dùng để kiểm chứng nằm ở §2.2.4.
- Weatherford, L. R., & Kimes, S. E. (2003). A comparison of forecasting methods for hotel revenue management.
  *International Journal of Forecasting* 19(3), 401–415. Đây là nguồn của mô hình pickup.
- Acklam, P. J. (2003). An algorithm for computing the inverse normal cumulative distribution function. Hàm Φ⁻¹
  trong code dùng thuật toán này.
