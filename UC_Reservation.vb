Imports System.Data
Imports System.Data.SqlClient

Public Class UC_Reservation

    Private ReadOnly connectionString As String =
        "Server=DESKTOP-060GL7S\SQLEXPRESS;Database=POS;Integrated Security=True;TrustServerCertificate=True;"

    Private Sub UC_Reservation_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        ConfigureGrid()
        LoadTables()
        LoadReservations()
    End Sub

    Private Sub LoadTables()
        Dim dt As New DataTable()
        Try
            Using conn As SqlConnection = DatabaseConnection.GetConnection()
                Using da As New SqlDataAdapter("SELECT TableID, TableNumber FROM Tables ORDER BY TableNumber", conn)
                    da.Fill(dt)
                End Using
            End Using

            CmbTables.DataSource = dt
            CmbTables.DisplayMember = "TableNumber"
            CmbTables.ValueMember = "TableID"
            CmbTables.SelectedIndex = -1
        Catch ex As Exception
            MessageBox.Show("Failed to load tables: " & ex.Message, "DB Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub ConfigureGrid()
        DgvReservations.AutoGenerateColumns = True
        DgvReservations.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        DgvReservations.ReadOnly = True
        DgvReservations.AllowUserToAddRows = False
        DgvReservations.AllowUserToDeleteRows = False
        DgvReservations.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        DgvReservations.AllowUserToResizeColumns = False
    End Sub

    ' When fromTodayOnly = True the grid shows rows with DateReserved >= today (ignores time-of-day).
    Private Sub LoadReservations(Optional fromTodayOnly As Boolean = True)
        Dim sql As String
        If fromTodayOnly Then
            sql = "SELECT * FROM Reservations WHERE CAST(DateReserved AS date) >= @Date ORDER BY DateReserved, TimeSlot"
        Else
            sql = "SELECT * FROM Reservations ORDER BY DateReserved, TimeSlot"
        End If

        Dim dt As New DataTable()

        Try
            Using conn As New SqlConnection(connectionString)
                Using cmd As New SqlCommand(sql, conn)
                    If fromTodayOnly Then
                        cmd.Parameters.Add("@Date", SqlDbType.Date).Value = DateTime.Today
                    End If

                    Using da As New SqlDataAdapter(cmd)
                        da.Fill(dt)
                    End Using
                End Using
            End Using

            DgvReservations.DataSource = dt
        Catch ex As Exception
            MessageBox.Show("Failed to load data: " & ex.Message, "Load error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub btnSave_Click(sender As Object, e As EventArgs) Handles btnSave.Click
        ' Basic required field validation
        If String.IsNullOrWhiteSpace(TxtName.Text) OrElse String.IsNullOrWhiteSpace(TxtPhone.Text) OrElse String.IsNullOrWhiteSpace(cmbTime.Text) Then
            MessageBox.Show("Please complete all required fields before saving.", "Missing Info", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Exit Sub
        End If

        If CmbTables.SelectedValue Is Nothing Then
            MessageBox.Show("Please select a table.", "Missing Table", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Exit Sub
        End If

        Dim selectedTableId As Integer
        Try
            selectedTableId = Convert.ToInt32(CmbTables.SelectedValue)
        Catch
            MessageBox.Show("Invalid table selection.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Exit Sub
        End Try

        Dim reservedDate As Date = DtpDate.Value.Date
        Dim timeSlot As String = cmbTime.Text.Trim()

        ' Duplicate check: only prevent if same date (date-only), same time slot AND same table.
        ' This allows multiple reservations at the same date/time as long as TableID differs.
        Dim checkSql As String = "SELECT COUNT(*) FROM Reservations WHERE CAST(DateReserved AS date)=@Date AND TimeSlot=@Time AND TableID=@TableID"
        Try
            Dim params = DatabaseConnection.CreateParameters("@Date", reservedDate, "@Time", timeSlot, "@TableID", selectedTableId)
            Dim existsObj As Object = DatabaseConnection.ExecuteScalar(checkSql, params)
            Dim exists As Integer = 0
            If existsObj IsNot Nothing AndAlso Not IsDBNull(existsObj) Then
                exists = Convert.ToInt32(existsObj)
            End If

            If exists > 0 Then
                ' If a record exists with same date+time+table, show error and stop.
                MessageBox.Show("That table is already reserved for the selected date and time. Please choose another table or time.", "Duplicate Reservation", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Exit Sub
            End If
        Catch ex As Exception
            MessageBox.Show("Error checking existing reservation: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Exit Sub
        End Try

        ' Insert new reservation (allowed if same date/time but different table)
        Dim insertSql As String = "INSERT INTO Reservations (CustomerName, PhoneNumber, DateReserved, TimeSlot, TableID, Guests, SpecialRequest) " &
                                  "VALUES (@Name, @Phone, @Date, @Time, @TableID, @Guests, @Request)"
        Try
            Dim parameters = DatabaseConnection.CreateParameters("@Name", TxtName.Text.Trim(),
                                                                 "@Phone", TxtPhone.Text.Trim(),
                                                                 "@Date", DtpDate.Value,
                                                                 "@Time", timeSlot,
                                                                 "@TableID", selectedTableId,
                                                                 "@Guests", Convert.ToInt32(nudGuests.Value),
                                                                 "@Request", TxtRequests.Text.Trim())

            DatabaseConnection.ExecuteNonQuery(insertSql, parameters)

            MessageBox.Show("Reservation saved successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information)

            ' Refresh grid to show today and future reservations (including the new one)
            LoadReservations(fromTodayOnly:=True)

            ' Clear inputs
            TxtName.Clear()
            TxtPhone.Clear()
            TxtRequests.Clear()
            nudGuests.Value = 1
            cmbTime.SelectedIndex = -1
            CmbTables.SelectedIndex = -1
            DtpDate.Value = DateTime.Today
        Catch ex As Exception
            MessageBox.Show("Error saving reservation: " & ex.Message, "Save error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub btnSearch_Click(sender As Object, e As EventArgs) Handles btnSearch.Click
        Dim searchText As String = If(txtSearch IsNot Nothing, txtSearch.Text.Trim(), String.Empty)

        Dim sql As String
        Dim dt As New DataTable()
        If String.IsNullOrEmpty(searchText) Then
            LoadReservations(fromTodayOnly:=True)
            Return
        Else
            sql = "SELECT * FROM Reservations WHERE CAST(DateReserved AS date) >= @Date AND CustomerName LIKE @Name ORDER BY DateReserved, TimeSlot"
        End If

        Try
            Using conn As SqlConnection = DatabaseConnection.GetConnection()
                Using cmd As New SqlCommand(sql, conn)
                    cmd.Parameters.Add("@Date", SqlDbType.Date).Value = DateTime.Today
                    cmd.Parameters.AddWithValue("@Name", "%" & searchText & "%")
                    Using da As New SqlDataAdapter(cmd)
                        da.Fill(dt)
                    End Using
                End Using
            End Using

            DgvReservations.DataSource = dt
        Catch ex As Exception
            MessageBox.Show("Search failed: " & ex.Message, "Search error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

End Class