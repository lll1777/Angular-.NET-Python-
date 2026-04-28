from datetime import datetime, timedelta
from typing import List, Dict, Any, Optional
from dataclasses import dataclass
import numpy as np
import pandas as pd
from enum import Enum

class AbnormalType(Enum):
    LATE = "late"
    EARLY_LEAVE = "early_leave"
    ABSENT = "absent"
    CLOCK_IN_MISSING = "clock_in_missing"
    CLOCK_OUT_MISSING = "clock_out_missing"
    UNUSUAL_TIME = "unusual_time"
    LOCATION_MISMATCH = "location_mismatch"

@dataclass
class AbnormalDetectionResult:
    employee_id: str
    employee_name: str
    date: datetime
    abnormal_type: AbnormalType
    description: str
    confidence: float
    details: Dict[str, Any]

class AbnormalDetectionService:
    def __init__(self):
        self.late_threshold_minutes = 15
        self.early_leave_threshold_minutes = 15
        self.unusual_time_threshold_hours = 2
        self.location_mismatch_threshold_km = 1.0
        
    def detect_abnormalities(
        self,
        attendance_records: List[Dict],
        shift_schedules: List[Dict],
        employee_profiles: List[Dict]
    ) -> List[AbnormalDetectionResult]:
        results = []
        
        df_records = pd.DataFrame(attendance_records)
        df_schedules = pd.DataFrame(shift_schedules)
        df_employees = pd.DataFrame(employee_profiles)
        
        results.extend(self._detect_late(df_records, df_schedules))
        results.extend(self._detect_early_leave(df_records, df_schedules))
        results.extend(self._detect_absent(df_records, df_schedules))
        results.extend(self._detect_clock_missing(df_records, df_schedules))
        results.extend(self._detect_unusual_time(df_records, df_employees))
        results.extend(self._detect_anomaly_pattern(df_records, df_employees))
        
        return sorted(results, key=lambda x: x.date, reverse=True)
    
    def _detect_late(
        self,
        df_records: pd.DataFrame,
        df_schedules: pd.DataFrame
    ) -> List[AbnormalDetectionResult]:
        results = []
        
        if df_records.empty or df_schedules.empty:
            return results
        
        merged = pd.merge(
            df_records,
            df_schedules,
            on=['employee_id', 'date'],
            how='left',
            suffixes=('', '_schedule')
        )
        
        for _, row in merged.iterrows():
            if pd.notna(row.get('clock_in_time')) and pd.notna(row.get('start_time')):
                clock_in_time = pd.to_datetime(row['clock_in_time'])
                schedule_start = pd.to_datetime(f"{row['date']} {row['start_time']}")
                
                late_minutes = (clock_in_time - schedule_start).total_seconds() / 60
                
                if late_minutes > self.late_threshold_minutes:
                    confidence = min(late_minutes / 60, 1.0)
                    results.append(AbnormalDetectionResult(
                        employee_id=row['employee_id'],
                        employee_name=row.get('employee_name', ''),
                        date=pd.to_datetime(row['date']),
                        abnormal_type=AbnormalType.LATE,
                        description=f"迟到 {int(late_minutes)} 分钟",
                        confidence=confidence,
                        details={
                            'clock_in_time': str(clock_in_time),
                            'scheduled_start': str(schedule_start),
                            'late_minutes': late_minutes
                        }
                    ))
        
        return results
    
    def _detect_early_leave(
        self,
        df_records: pd.DataFrame,
        df_schedules: pd.DataFrame
    ) -> List[AbnormalDetectionResult]:
        results = []
        
        if df_records.empty or df_schedules.empty:
            return results
        
        merged = pd.merge(
            df_records,
            df_schedules,
            on=['employee_id', 'date'],
            how='left',
            suffixes=('', '_schedule')
        )
        
        for _, row in merged.iterrows():
            if pd.notna(row.get('clock_out_time')) and pd.notna(row.get('end_time')):
                clock_out_time = pd.to_datetime(row['clock_out_time'])
                schedule_end = pd.to_datetime(f"{row['date']} {row['end_time']}")
                
                early_minutes = (schedule_end - clock_out_time).total_seconds() / 60
                
                if early_minutes > self.early_leave_threshold_minutes:
                    confidence = min(early_minutes / 60, 1.0)
                    results.append(AbnormalDetectionResult(
                        employee_id=row['employee_id'],
                        employee_name=row.get('employee_name', ''),
                        date=pd.to_datetime(row['date']),
                        abnormal_type=AbnormalType.EARLY_LEAVE,
                        description=f"早退 {int(early_minutes)} 分钟",
                        confidence=confidence,
                        details={
                            'clock_out_time': str(clock_out_time),
                            'scheduled_end': str(schedule_end),
                            'early_minutes': early_minutes
                        }
                    ))
        
        return results
    
    def _detect_absent(
        self,
        df_records: pd.DataFrame,
        df_schedules: pd.DataFrame
    ) -> List[AbnormalDetectionResult]:
        results = []
        
        if df_schedules.empty:
            return results
        
        scheduled_dates = set(zip(df_schedules['employee_id'], df_schedules['date']))
        actual_dates = set(zip(df_records['employee_id'], df_records['date'])) if not df_records.empty else set()
        
        absent_pairs = scheduled_dates - actual_dates
        
        for employee_id, date in absent_pairs:
            schedule = df_schedules[
                (df_schedules['employee_id'] == employee_id) & 
                (df_schedules['date'] == date)
            ].iloc[0]
            
            results.append(AbnormalDetectionResult(
                employee_id=employee_id,
                employee_name=schedule.get('employee_name', ''),
                date=pd.to_datetime(date),
                abnormal_type=AbnormalType.ABSENT,
                description="当日无打卡记录，视为旷工",
                confidence=1.0,
                details={
                    'scheduled_shift': schedule.get('shift_type', 'unknown')
                }
            ))
        
        return results
    
    def _detect_clock_missing(
        self,
        df_records: pd.DataFrame,
        df_schedules: pd.DataFrame
    ) -> List[AbnormalDetectionResult]:
        results = []
        
        if df_records.empty:
            return results
        
        for _, row in df_records.iterrows():
            clock_in = row.get('clock_in_time')
            clock_out = row.get('clock_out_time')
            
            if pd.isna(clock_in) and not pd.isna(clock_out):
                results.append(AbnormalDetectionResult(
                    employee_id=row['employee_id'],
                    employee_name=row.get('employee_name', ''),
                    date=pd.to_datetime(row['date']),
                    abnormal_type=AbnormalType.CLOCK_IN_MISSING,
                    description="缺少上班打卡记录",
                    confidence=0.9,
                    details={
                        'clock_out_time': str(clock_out)
                    }
                ))
            
            if pd.isna(clock_out) and not pd.isna(clock_in):
                results.append(AbnormalDetectionResult(
                    employee_id=row['employee_id'],
                    employee_name=row.get('employee_name', ''),
                    date=pd.to_datetime(row['date']),
                    abnormal_type=AbnormalType.CLOCK_OUT_MISSING,
                    description="缺少下班打卡记录",
                    confidence=0.9,
                    details={
                        'clock_in_time': str(clock_in)
                    }
                ))
        
        return results
    
    def _detect_unusual_time(
        self,
        df_records: pd.DataFrame,
        df_employees: pd.DataFrame
    ) -> List[AbnormalDetectionResult]:
        results = []
        
        if df_records.empty:
            return results
        
        employee_avg_times = df_records.groupby('employee_id').agg({
            'clock_in_time': lambda x: pd.to_datetime(x).dt.hour.mean() if len(x) > 5 else None,
            'clock_out_time': lambda x: pd.to_datetime(x).dt.hour.mean() if len(x) > 5 else None
        }).reset_index()
        
        for _, row in df_records.iterrows():
            emp_id = row['employee_id']
            avg = employee_avg_times[employee_avg_times['employee_id'] == emp_id]
            
            if avg.empty:
                continue
            
            avg_in = avg.iloc[0]['clock_in_time']
            avg_out = avg.iloc[0]['clock_out_time']
            
            if pd.notna(avg_in) and pd.notna(row.get('clock_in_time')):
                actual_in = pd.to_datetime(row['clock_in_time']).hour
                if abs(actual_in - avg_in) > self.unusual_time_threshold_hours:
                    results.append(AbnormalDetectionResult(
                        employee_id=row['employee_id'],
                        employee_name=row.get('employee_name', ''),
                        date=pd.to_datetime(row['date']),
                        abnormal_type=AbnormalType.UNUSUAL_TIME,
                        description=f"上班打卡时间异常，与平均时间相差 {int(abs(actual_in - avg_in))} 小时",
                        confidence=0.7,
                        details={
                            'actual_in_hour': actual_in,
                            'avg_in_hour': avg_in
                        }
                    ))
        
        return results
    
    def _detect_anomaly_pattern(
        self,
        df_records: pd.DataFrame,
        df_employees: pd.DataFrame
    ) -> List[AbnormalDetectionResult]:
        results = []
        
        if df_records.empty or len(df_records) < 10:
            return results
        
        employee_stats = df_records.groupby('employee_id').agg({
            'late_minutes': ['mean', 'std', 'count'],
            'early_leave_minutes': ['mean', 'std']
        }).reset_index()
        
        employee_stats.columns = ['_'.join(col).strip() for col in employee_stats.columns.values]
        
        for _, emp_stats in employee_stats.iterrows():
            emp_id = emp_stats['employee_id_']
            
            if emp_stats['late_minutes_count'] < 5:
                continue
            
            emp_records = df_records[df_records['employee_id'] == emp_id].tail(7)
            
            recent_late_days = sum(1 for _, r in emp_records.iterrows() 
                                   if pd.notna(r.get('late_minutes')) and r['late_minutes'] > 0)
            
            if recent_late_days >= 3:
                latest_record = emp_records.iloc[-1]
                results.append(AbnormalDetectionResult(
                    employee_id=emp_id,
                    employee_name=latest_record.get('employee_name', ''),
                    date=pd.to_datetime(latest_record['date']),
                    abnormal_type=AbnormalType.UNUSUAL_TIME,
                    description=f"连续迟到模式：最近7天内迟到 {recent_late_days} 天",
                    confidence=0.8,
                    details={
                        'recent_late_days': recent_late_days,
                        'period_days': 7
                    }
                ))
        
        return results
    
    def detect_turnover_risk(
        self,
        employee_data: List[Dict],
        attendance_history: List[Dict],
        salary_history: List[Dict]
    ) -> List[Dict]:
        results = []
        
        for emp in employee_data:
            emp_id = emp['id']
            
            emp_attendance = [a for a in attendance_history if a['employee_id'] == emp_id]
            emp_salary = [s for s in salary_history if s['employee_id'] == emp_id]
            
            risk_score = self._calculate_turnover_risk(emp, emp_attendance, emp_salary)
            
            results.append({
                'employee_id': emp_id,
                'employee_name': emp.get('name', ''),
                'department': emp.get('department', ''),
                'position': emp.get('position', ''),
                'risk_score': risk_score,
                'risk_level': self._get_risk_level(risk_score),
                'factors': self._get_risk_factors(emp, emp_attendance, emp_salary),
                'prediction_date': datetime.now().isoformat()
            })
        
        return sorted(results, key=lambda x: x['risk_score'], reverse=True)
    
    def _calculate_turnover_risk(
        self,
        emp: Dict,
        attendance: List[Dict],
        salary: List[Dict]
    ) -> float:
        score = 50.0
        
        if attendance:
            recent_attendance = attendance[-30:] if len(attendance) > 30 else attendance
            absent_days = sum(1 for a in recent_attendance if a.get('status') == 'Absent')
            late_days = sum(1 for a in recent_attendance if a.get('late_minutes', 0) > 0)
            
            if absent_days > 3:
                score += 15
            if late_days > 5:
                score += 10
        
        if len(attendance) > 0:
            attendance_trend = self._analyze_attendance_trend(attendance)
            if attendance_trend < -0.1:
                score += 15
        
        tenure_years = emp.get('tenure_years', 0)
        if tenure_years < 1:
            score += 20
        elif tenure_years < 3:
            score += 10
        
        if salary:
            latest_salary = salary[-1]
            salary_growth = self._calculate_salary_growth(salary)
            if salary_growth < 0.05:
                score += 15
        
        performance_rating = emp.get('performance_rating', 3)
        if performance_rating < 2:
            score += 10
        elif performance_rating > 4:
            score += 5
        
        return min(max(score, 0), 100)
    
    def _analyze_attendance_trend(self, attendance: List[Dict]) -> float:
        if len(attendance) < 14:
            return 0
        
        df = pd.DataFrame(attendance)
        df['date'] = pd.to_datetime(df['date'])
        df = df.sort_values('date')
        
        df['week'] = df['date'].dt.isocalendar().week
        weekly_attendance = df.groupby('week').agg({
            'work_hours': 'mean'
        }).reset_index()
        
        if len(weekly_attendance) < 2:
            return 0
        
        x = np.arange(len(weekly_attendance))
        y = weekly_attendance['work_hours'].values
        
        if len(x) < 2 or len(y) < 2:
            return 0
        
        try:
            slope, _ = np.polyfit(x, y, 1)
            return slope
        except:
            return 0
    
    def _calculate_salary_growth(self, salary_history: List[Dict]) -> float:
        if len(salary_history) < 2:
            return 0
        
        sorted_salary = sorted(salary_history, key=lambda x: x.get('date', ''))
        first = sorted_salary[0].get('net_salary', 0)
        last = sorted_salary[-1].get('net_salary', 0)
        
        if first == 0:
            return 0
        
        return (last - first) / first
    
    def _get_risk_level(self, score: float) -> str:
        if score >= 75:
            return 'high'
        elif score >= 50:
            return 'medium'
        else:
            return 'low'
    
    def _get_risk_factors(
        self,
        emp: Dict,
        attendance: List[Dict],
        salary: List[Dict]
    ) -> List[Dict]:
        factors = []
        
        tenure_years = emp.get('tenure_years', 0)
        if tenure_years < 1:
            factors.append({
                'factor': 'tenure',
                'severity': 'high',
                'description': f'入职不满1年（{tenure_years*12:.0f}个月）'
            })
        
        if attendance:
            recent = attendance[-30:]
            absent_days = sum(1 for a in recent if a.get('status') == 'Absent')
            if absent_days > 3:
                factors.append({
                    'factor': 'absenteeism',
                    'severity': 'high',
                    'description': f'近30天内旷工{absent_days}天'
                })
        
        performance_rating = emp.get('performance_rating', 3)
        if performance_rating < 2:
            factors.append({
                'factor': 'performance',
                'severity': 'medium',
                'description': f'绩效评分较低（{performance_rating}分）'
            })
        elif performance_rating > 4:
            factors.append({
                'factor': 'performance',
                'severity': 'low',
                'description': f'高绩效员工存在被挖角风险（{performance_rating}分）'
            })
        
        return factors
