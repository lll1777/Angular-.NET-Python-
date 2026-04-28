import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

export interface AttendanceRecord {
  id: string;
  employeeId: string;
  employeeName: string;
  date: Date;
  clockInTime: Date | null;
  clockOutTime: Date | null;
  clockInLocation: string | null;
  clockOutLocation: string | null;
  status: AttendanceStatus;
  shiftType: ShiftType;
  scheduledStartTime: string;
  scheduledEndTime: string;
  workHours: number;
  lateMinutes: number;
  earlyLeaveMinutes: number;
}

export interface ShiftSchedule {
  id: string;
  employeeId: string;
  employeeName: string;
  date: Date;
  shiftType: ShiftType;
  startTime: string;
  endTime: string;
  status: string;
}

export interface AttendanceStatistics {
  totalDays: number;
  attendanceDays: number;
  lateDays: number;
  absentDays: number;
  overtimeHours: number;
  leaveDays: number;
  averageWorkHours: number;
  attendanceRate: number;
}

export enum AttendanceStatus {
  Scheduled = 0,
  CheckedIn = 1,
  CheckedOut = 2,
  Late = 3,
  EarlyLeave = 4,
  Absent = 5,
  Leave = 6,
  Overtime = 7
}

export enum ShiftType {
  Morning = 1,
  Afternoon = 2,
  Night = 3,
  Flexible = 4
}

@Injectable({
  providedIn: 'root'
})
export class AttendanceService {
  private apiUrl = `${environment.apiUrl}/attendance`;

  constructor(private http: HttpClient) { }

  clockIn(employeeId: string, clockInTime: Date, location?: string): Observable<AttendanceRecord> {
    let params = new HttpParams()
      .set('employeeId', employeeId)
      .set('clockInTime', clockInTime.toISOString());
    
    if (location) {
      params = params.set('location', location);
    }

    return this.http.post<AttendanceRecord>(`${this.apiUrl}/clock-in`, null, { params });
  }

  clockOut(employeeId: string, clockOutTime: Date, location?: string): Observable<AttendanceRecord> {
    let params = new HttpParams()
      .set('employeeId', employeeId)
      .set('clockOutTime', clockOutTime.toISOString());
    
    if (location) {
      params = params.set('location', location);
    }

    return this.http.post<AttendanceRecord>(`${this.apiUrl}/clock-out`, null, { params });
  }

  getTodayRecords(departmentId?: string): Observable<AttendanceRecord[]> {
    let params = new HttpParams();
    if (departmentId) {
      params = params.set('departmentId', departmentId);
    }
    return this.http.get<AttendanceRecord[]>(`${this.apiUrl}/today`, { params });
  }

  getStatistics(year: number, month: number, departmentId?: string): Observable<AttendanceStatistics> {
    let params = new HttpParams()
      .set('year', year)
      .set('month', month);
    
    if (departmentId) {
      params = params.set('departmentId', departmentId);
    }

    return this.http.get<AttendanceStatistics>(`${this.apiUrl}/statistics`, { params });
  }

  getById(id: string): Observable<AttendanceRecord> {
    return this.http.get<AttendanceRecord>(`${this.apiUrl}/${id}`);
  }

  generateSchedule(
    employeeIds: string[],
    startDate: Date,
    endDate: Date,
    shiftType: ShiftType
  ): Observable<ShiftSchedule[]> {
    return this.http.post<ShiftSchedule[]>(`${this.apiUrl}/generate-schedule`, {
      employeeIds,
      startDate,
      endDate,
      shiftType
    });
  }
}
