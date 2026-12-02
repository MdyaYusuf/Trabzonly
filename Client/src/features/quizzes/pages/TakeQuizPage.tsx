import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Navigate, useNavigate, useParams } from 'react-router-dom'
import { toast } from 'react-toastify'
import { useAppSelector } from '@/core/store/hooks'
import { ContentNotFoundPage } from '@/features/status/pages/ContentNotFoundPage'
import { TakeQuizHeader } from '../components/TakeQuizHeader'
import {
  TakeQuizProgress,
  type QuestionStatus,
} from '../components/TakeQuizProgress'
import {
  TakeQuizQuestionPanel,
  type TakeQuestionFeedback,
} from '../components/TakeQuizQuestionPanel'
import { TakeQuizSidebar } from '../components/TakeQuizSidebar'
import quizService from '../quizService'
import type { QuizTakeAnswerDto, QuizTakeDto, UserQuizResultResponseDto } from '../quizTypes'
import {
  QUIZ_SECONDS_PER_QUESTION,
  secondsToTimeSpanString,
  shuffleInPlace,
} from '../utils/quizFormat'

export type QuizResultLocationState = {
  result: UserQuizResultResponseDto
  quizTitle: string
  correctCount: number
  totalCount: number
}

type QuestionPhase = 'answering' | 'checking' | 'revealed'

type TakeQuizCountdownProps = {
  phase: QuestionPhase
  questionId: number
  secondsPerQuestion: number
  onExpire: () => void
  children: (remainingSeconds: number) => ReactNode
}

function TakeQuizCountdown({
  phase,
  questionId,
  secondsPerQuestion,
  onExpire,
  children,
}: TakeQuizCountdownProps) {
  const [remainingSeconds, setRemainingSeconds] = useState(secondsPerQuestion)
  const hasExpiredRef = useRef(false)
  const onExpireRef = useRef(onExpire)
  const previousPhaseRef = useRef(phase)
  const previousQuestionIdRef = useRef(questionId)

  useEffect(() => {
    onExpireRef.current = onExpire
  }, [onExpire])

  useEffect(() => {
    const questionChanged = previousQuestionIdRef.current !== questionId
    const restarted =
      previousPhaseRef.current !== 'answering' && phase === 'answering'

    previousPhaseRef.current = phase
    previousQuestionIdRef.current = questionId

    if (questionChanged || restarted) {
      hasExpiredRef.current = false
      setRemainingSeconds(secondsPerQuestion)
    }
  }, [phase, questionId, secondsPerQuestion])

  useEffect(() => {
    if (phase !== 'answering') {
      return
    }

    const intervalId = window.setInterval(() => {
      setRemainingSeconds((current) => Math.max(0, current - 1))
    }, 1000)

    return () => {
      window.clearInterval(intervalId)
    }
  }, [phase, questionId])

  useEffect(() => {
    if (phase !== 'answering' || remainingSeconds > 0 || hasExpiredRef.current) {
      return
    }

    hasExpiredRef.current = true
    onExpireRef.current()
  }, [phase, remainingSeconds])

  return children(remainingSeconds)
}

export function TakeQuizPage() {
  const { quizId: quizIdParam } = useParams<{ quizId: string }>()
  const quizId = Number(quizIdParam)
  const hasValidQuizId = Number.isFinite(quizId) && quizId > 0
  const navigate = useNavigate()
  const isAuthenticated = useAppSelector((state) => state.auth.isAuthenticated)

  const [quiz, setQuiz] = useState<QuizTakeDto | null>(null)
  const [loadError, setLoadError] = useState(false)
  const [isLoading, setIsLoading] = useState(true)
  const [currentIndex, setCurrentIndex] = useState(0)
  const [shuffledOptions, setShuffledOptions] = useState<QuizTakeAnswerDto[]>([])
  const [phase, setPhase] = useState<QuestionPhase>('answering')
  const [feedbackByQuestion, setFeedbackByQuestion] = useState<
    Record<number, TakeQuestionFeedback>
  >({})
  const [selectedAnswers, setSelectedAnswers] = useState<Record<number, number>>({})
  const [isSubmitting, setIsSubmitting] = useState(false)

  const startedAtRef = useRef(0)
  const resolveLockRef = useRef(false)
  const finishedRef = useRef(false)
  const selectedAnswersRef = useRef<Record<number, number>>({})
  const feedbackByQuestionRef = useRef<Record<number, TakeQuestionFeedback>>({})

  useEffect(() => {
    selectedAnswersRef.current = selectedAnswers
    feedbackByQuestionRef.current = feedbackByQuestion
  }, [selectedAnswers, feedbackByQuestion])

  const authNoticeShownRef = useRef(false)

  useEffect(() => {
    if (isAuthenticated || authNoticeShownRef.current) {
      return
    }

    authNoticeShownRef.current = true
    toast.info('Quiz çözmek için giriş yapmalısınız.')
    navigate('/quizler', { replace: true })
  }, [isAuthenticated, navigate])

  useEffect(() => {
    if (!isAuthenticated || !hasValidQuizId) {
      return
    }

    let cancelled = false

    async function loadQuiz() {
      setIsLoading(true)
      setLoadError(false)

      try {
        const result = await quizService.getTake(quizId)

        if (cancelled) {
          return
        }

        if (result.success && result.data && result.data.questions.length > 0) {
          const ordered = [...result.data.questions].sort((a, b) => a.sortOrder - b.sortOrder)
          setQuiz({ ...result.data, questions: ordered })
          startedAtRef.current = Date.now()
          finishedRef.current = false
          setCurrentIndex(0)
          setFeedbackByQuestion({})
          setSelectedAnswers({})
          toast.info('Quiz başladı. Bol şans!')
        } else {
          setQuiz(null)
          setLoadError(true)
        }
      } catch {
        if (cancelled) {
          return
        }

        setQuiz(null)
        setLoadError(true)
      } finally {
        if (!cancelled) {
          setIsLoading(false)
        }
      }
    }

    void loadQuiz()

    return () => {
      cancelled = true
    }
  }, [isAuthenticated, hasValidQuizId, quizId])

  const question = quiz?.questions[currentIndex] ?? null

  const questionId = question?.id ?? null
  const [shuffledQuestionId, setShuffledQuestionId] = useState<number | null>(null)

  if (question && shuffledQuestionId !== question.id) {
    setShuffledQuestionId(question.id)
    setPhase('answering')
    setShuffledOptions(shuffleInPlace([...question.answers]))
  }

  useEffect(() => {
    resolveLockRef.current = false
  }, [questionId])

  async function resolveAnswer(answerId: number | null) {
    if (!quiz || !question || resolveLockRef.current || finishedRef.current) {
      return
    }

    resolveLockRef.current = true
    setPhase('checking')

    try {
      const result = await quizService.checkAnswer({
        quizId: quiz.id,
        questionId: question.id,
        answerId,
      })

      if (!result.success || !result.data) {
        resolveLockRef.current = false
        setPhase('answering')
        return
      }

      if (answerId != null) {
        setSelectedAnswers((prev) => ({
          ...prev,
          [question.id]: answerId,
        }))
      }

      const feedback: TakeQuestionFeedback = {
        isCorrect: result.data.isCorrect,
        correctAnswerId: result.data.correctAnswerId,
        explanation: result.data.explanation,
        selectedAnswerId: answerId,
      }

      setFeedbackByQuestion((prev) => ({
        ...prev,
        [question.id]: feedback,
      }))
      setPhase('revealed')
    } catch {
      resolveLockRef.current = false
      setPhase('answering')
    }
  }

  const resolveAnswerRef = useRef(resolveAnswer)

  useEffect(() => {
    resolveAnswerRef.current = resolveAnswer
  })

  async function submitAndFinish(finalAnswers: Record<number, number>) {
    if (!quiz || finishedRef.current || isSubmitting) {
      return
    }

    finishedRef.current = true
    setIsSubmitting(true)

    const elapsedSeconds = Math.max(
      1,
      Math.round((Date.now() - startedAtRef.current) / 1000),
    )

    const answers = Object.entries(finalAnswers).map(([questionId, answerId]) => ({
      questionId: Number(questionId),
      answerId,
    }))

    try {
      const result = await quizService.submit({
        quizId: quiz.id,
        completionTime: secondsToTimeSpanString(elapsedSeconds),
        answers,
      })

      if (!result.success || !result.data) {
        finishedRef.current = false
        return
      }

      const correctCount = Object.values(feedbackByQuestionRef.current).filter(
        (item) => item.isCorrect,
      ).length

      navigate(`/quizler/${quiz.id}/sonuc`, {
        replace: true,
        state: {
          result: result.data,
          quizTitle: quiz.title,
          correctCount,
          totalCount: quiz.questions.length,
        } satisfies QuizResultLocationState,
      })
    } catch {
      finishedRef.current = false
    } finally {
      setIsSubmitting(false)
    }
  }

  function goNext() {
    if (!quiz || !question) {
      return
    }

    if (currentIndex >= quiz.questions.length - 1) {
      void submitAndFinish(selectedAnswersRef.current)
      return
    }

    setCurrentIndex((prev) => prev + 1)
  }

  if (!isAuthenticated) {
    return null
  }

  if (!hasValidQuizId) {
    return <Navigate to="/quizler" replace />
  }

  if (isLoading) {
    return (
      <main className="min-h-screen w-full bg-background pt-16 sm:pt-20">
        <div className="mx-auto max-w-[1360px] px-4 py-space-xl sm:px-6 lg:px-12">
          <p className="font-body text-body-md text-on-surface-variant">Quiz yükleniyor...</p>
        </div>
      </main>
    )
  }

  if (loadError || !quiz || !question) {
    return (
      <ContentNotFoundPage
        secondaryTo="/quizler"
        secondaryLabel="Quizlere Göz At"
        secondaryIcon="quiz"
      />
    )
  }

  const statuses: QuestionStatus[] = quiz.questions.map((q, index) => {
    const feedback = feedbackByQuestion[q.id]

    if (feedback) {
      return feedback.isCorrect ? 'correct' : 'incorrect'
    }

    if (index === currentIndex) {
      return 'current'
    }

    return 'upcoming'
  })

  return (
    <main className="min-h-screen w-full bg-background pt-16 sm:pt-20">
      <div className="mx-auto flex w-full max-w-[1360px] flex-col gap-space-md px-4 py-space-md sm:px-6 lg:px-12">
        <TakeQuizHeader
          title={quiz.title}
          categoryName={quiz.categoryName}
          questionCount={quiz.questions.length}
        />
        <TakeQuizProgress
          currentIndex={currentIndex}
          total={quiz.questions.length}
          statuses={statuses}
        />

        <div className="grid grid-cols-1 items-start gap-space-md lg:grid-cols-12 lg:gap-gutter">
          <div className="lg:col-span-8">
            <TakeQuizCountdown
              key={question.id}
              phase={phase}
              questionId={question.id}
              secondsPerQuestion={QUIZ_SECONDS_PER_QUESTION}
              onExpire={() => {
                void resolveAnswerRef.current(null)
              }}
            >
              {(remainingSeconds) => (
                <TakeQuizQuestionPanel
                  questionNumber={currentIndex + 1}
                  categoryLabel={quiz.categoryName}
                  points={question.points}
                  prompt={question.text}
                  options={shuffledOptions}
                  phase={phase}
                  feedback={feedbackByQuestion[question.id] ?? null}
                  remainingSeconds={remainingSeconds}
                  onSelect={(optionId) => {
                    void resolveAnswer(optionId)
                  }}
                  onNext={goNext}
                  isLast={currentIndex === quiz.questions.length - 1}
                  isSubmitting={isSubmitting}
                />
              )}
            </TakeQuizCountdown>
          </div>
          <div className="lg:col-span-4">
            <TakeQuizSidebar />
          </div>
        </div>
      </div>
    </main>
  )
}
