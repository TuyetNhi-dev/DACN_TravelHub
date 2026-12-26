# Kết quả backtest dự báo số khách (sinh tự động)

Chạy ngày 26/12/2026 bằng `ForecastEvaluationRun`, engine SSA: SSA (C# thuần), 7 giây. Không sửa tay file này; nhận xét ở forecast-evaluation.md.

- Lịch sử: 3966 lịch đã đi (3965 mô phỏng, 1 thật).
- Tập kiểm tra: 1492 lịch khởi hành từ 31/03/2026 đến trước 26/12/2026; mỗi lịch dự báo ở mốc còn 30, 14, 7 ngày chỉ với các lịch đã đi trước mốc đó.

## Mốc còn 30 ngày

| Phương pháp | n | MAE | RMSE | MAPE (n') | Độ phủ 10–90% | Precision thiếu khách | Recall thiếu khách | Lịch thiếu thật |
|---|---|---|---|---|---|---|---|---|
| naive | 1492 | 7.20 | 8.14 | 38.4% (1492) | 85% | 13% | 100% | 78 |
| **pickup** | 1492 | 2.12 | 2.71 | 12.3% (1492) | 86% | 62% | 50% | 78 |
| seasonal | 1492 | 2.92 | 3.81 | 16.2% (1492) | 70% | 44% | 60% | 78 |

## Mốc còn 14 ngày

| Phương pháp | n | MAE | RMSE | MAPE (n') | Độ phủ 10–90% | Precision thiếu khách | Recall thiếu khách | Lịch thiếu thật |
|---|---|---|---|---|---|---|---|---|
| naive | 1492 | 3.48 | 4.03 | 18.8% (1492) | 89% | 29% | 100% | 78 |
| **pickup** | 1492 | 1.26 | 1.66 | 7.3% (1492) | 89% | 69% | 77% | 78 |
| seasonal | 1492 | 1.38 | 1.88 | 7.8% (1492) | 83% | 67% | 82% | 78 |

## Mốc còn 7 ngày

| Phương pháp | n | MAE | RMSE | MAPE (n') | Độ phủ 10–90% | Precision thiếu khách | Recall thiếu khách | Lịch thiếu thật |
|---|---|---|---|---|---|---|---|---|
| naive | 1492 | 1.72 | 2.13 | 9.3% (1492) | 89% | 45% | 100% | 78 |
| pickup | 1492 | 0.89 | 1.18 | 5.1% (1492) | 87% | 75% | 91% | 78 |
| **seasonal** | 1492 | 0.88 | 1.19 | 5.1% (1492) | 86% | 76% | 94% | 78 |

In đậm: MAE thấp nhất ở mốc đó. MAPE bỏ các lịch có số cuối bằng 0 (n' là số lịch còn lại).
