VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
  Persistable = 0  'NotPersistable
  DataBindingBehavior = 0  'vbNone
  DataSourceBehavior  = 0  'vbNone
  MTSTransactionMode  = 0  'NotAnMTSObject
END
Attribute VB_Name = "Counter"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = True
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
Option Explicit

Private m_total As Long

Public Sub Add(ByVal n As Long)
    m_total = m_total + n
End Sub

Public Property Get Total() As Long
    Total = m_total
End Property

' A literal outside ASCII, kept in the ANSI code page as VB6 saves it.
Public Property Get Word() As String
    Word = "café"
End Property
