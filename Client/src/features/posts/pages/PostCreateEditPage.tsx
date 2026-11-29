import { useEffect, useRef, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import categoryService from '../../categories/categoryService'
import type { CategoryResponseDto } from '../../categories/categoryTypes'
import {
  PostEditorForm,
  type PostEditorFormHandle,
} from '../components/PostEditorForm'
import {
  PostEditorSidebar,
  type PostEditorPollOptionDraft,
} from '../components/PostEditorSidebar'
import { PostEditorToolbar } from '../components/PostEditorToolbar'
import postService from '../postService'

type PostCreateEditPageProps = {
  mode?: 'create' | 'edit'
}

function createPollOptionDraft(text = ''): PostEditorPollOptionDraft {
  return {
    clientKey: crypto.randomUUID(),
    text,
  }
}

function createDefaultPollOptions(): PostEditorPollOptionDraft[] {
  return [createPollOptionDraft(), createPollOptionDraft()]
}

export function PostCreateEditPage({ mode: modeProp }: PostCreateEditPageProps) {
  const params = useParams<{ postId: string }>()
  const navigate = useNavigate()
  const mode = modeProp ?? (params.postId ? 'edit' : 'create')
  const postId = params.postId
  const cancelTo =
    mode === 'edit' && postId ? `/gonderiler/${postId}` : '/gonderiler'
  const editorFormRef = useRef<PostEditorFormHandle>(null)

  const [categories, setCategories] = useState<CategoryResponseDto[]>([])
  const [title, setTitle] = useState('')
  const [categoryId, setCategoryId] = useState<number | ''>('')
  const [initialSummary, setInitialSummary] = useState('')
  const [initialBody, setInitialBody] = useState('')
  const [hasBodyContent, setHasBodyContent] = useState(false)
  const [pollQuestion, setPollQuestion] = useState('')
  const [pollOptions, setPollOptions] = useState<PostEditorPollOptionDraft[]>(
    createDefaultPollOptions,
  )
  const [hasExistingPoll, setHasExistingPoll] = useState(false)
  const [existingPollQuestion, setExistingPollQuestion] = useState<string | null>(null)
  const [existingPollTotalVotes, setExistingPollTotalVotes] = useState(0)
  const [deactivatePoll, setDeactivatePoll] = useState(false)
  const [isActive, setIsActive] = useState(true)
  const [isLoading, setIsLoading] = useState(mode === 'edit')
  const [isSubmitting, setIsSubmitting] = useState(false)
  const [statusMessage, setStatusMessage] = useState<string | null>(null)

  const canPublish =
    title.trim().length > 0 && hasBodyContent && categoryId !== '' && !isSubmitting

  useEffect(() => {
    let cancelled = false

    async function loadCategories() {
      const result = await categoryService.getAll({ pageNumber: 1, pageSize: 50 })

      if (cancelled) {
        return
      }

      if (result.success && result.data) {
        setCategories(result.data.items.filter((category) => category.isActive))
      }
    }

    void loadCategories()

    return () => {
      cancelled = true
    }
  }, [])

  useEffect(() => {
    if (mode !== 'edit' || !postId) {
      return
    }

    const editPostId = postId
    let cancelled = false

    async function loadPost() {
      setIsLoading(true)

      try {
        const result = await postService.getById(editPostId)

        if (cancelled) {
          return
        }

        if (!result.success || !result.data) {
          setStatusMessage('Gönderi yüklenemedi.')
          return
        }

        const post = result.data
        setTitle(post.title)
        setCategoryId(post.categoryId)
        setInitialSummary(post.description ?? '')
        setInitialBody(post.content)
        setHasBodyContent(post.content.trim().length > 0)
        setIsActive(post.isActive)
        setHasExistingPoll(Boolean(post.poll))
        setExistingPollQuestion(post.poll?.question ?? null)
        setExistingPollTotalVotes(post.poll?.totalVotes ?? 0)
        setDeactivatePoll(false)
        setPollQuestion('')
        setPollOptions(createDefaultPollOptions())
      } catch {
        // apiClient already surfaces errors via toast
      } finally {
        if (!cancelled) {
          setIsLoading(false)
        }
      }
    }

    void loadPost()

    return () => {
      cancelled = true
    }
  }, [mode, postId])

  async function handlePublish() {
    const trimmedTitle = title.trim()
    const editorValues = editorFormRef.current?.getValues()
    const trimmedSummary = editorValues?.summary.trim() ?? ''
    const trimmedBody = editorValues?.body.trim() ?? ''

    if (!trimmedTitle || !trimmedBody || categoryId === '') {
      setStatusMessage('Başlık, kategori ve içerik zorunludur.')
      return
    }

    const filledOptions = pollOptions
      .map((option) => option.text.trim())
      .filter((option) => option.length > 0)
    const trimmedQuestion = pollQuestion.trim()
    const hasPollIntent = trimmedQuestion.length > 0 || filledOptions.length > 0
    const includePoll =
      !hasExistingPoll && trimmedQuestion.length > 0 && filledOptions.length >= 2

    if (hasPollIntent && !includePoll) {
      setStatusMessage('Anket için soru ve en az 2 seçenek gerekli.')
      return
    }

    setIsSubmitting(true)
    setStatusMessage(null)

    const pollPayload = includePoll
      ? {
          question: trimmedQuestion,
          options: filledOptions,
        }
      : undefined

    try {
      if (mode === 'edit' && postId) {
        const result = await postService.update({
          id: postId,
          title: trimmedTitle,
          description: trimmedSummary || undefined,
          content: trimmedBody,
          categoryId,
          isActive,
          poll: pollPayload,
          deactivatePoll: hasExistingPoll && deactivatePoll ? true : undefined,
        })

        if (!result.success) {
          return
        }

        navigate(`/gonderiler/${postId}`)
        return
      }

      const result = await postService.add({
        title: trimmedTitle,
        description: trimmedSummary || undefined,
        content: trimmedBody,
        categoryId,
        poll: pollPayload,
      })

      if (!result.success || !result.data) {
        return
      }

      navigate(`/gonderiler/${result.data.id}`)
    } catch {
      // apiClient already surfaces errors via toast
    } finally {
      setIsSubmitting(false)
    }
  }

  if (isLoading) {
    return (
      <main className="min-h-screen w-full bg-background pt-16 sm:pt-20">
        <p className="font-body py-space-xl text-center text-body-md text-on-surface-variant">
          Gönderi yükleniyor...
        </p>
      </main>
    )
  }

  return (
    <main className="min-h-screen w-full bg-background pt-16 sm:pt-20">
      <PostEditorToolbar
        mode={mode}
        cancelTo={cancelTo}
        title={title}
        categoryId={categoryId}
        categories={categories}
        isSubmitting={isSubmitting}
        canPublish={canPublish}
        onTitleChange={setTitle}
        onCategoryChange={setCategoryId}
        onPublish={() => {
          void handlePublish()
        }}
      />

      {statusMessage ? (
        <div className="w-full bg-surface-container-low">
          <div className="mx-auto max-w-[1360px] px-4 py-space-sm sm:px-6 lg:px-12">
            <p className="font-label text-label-md font-bold text-secondary">{statusMessage}</p>
          </div>
        </div>
      ) : null}

      <div className="w-full py-space-xl">
        <div className="mx-auto max-w-[1360px] px-4 sm:px-6 lg:px-12">
          <div className="grid grid-cols-1 items-stretch gap-gutter lg:grid-cols-12">
            <div className="lg:col-span-8">
              <PostEditorForm
                ref={editorFormRef}
                initialSummary={initialSummary}
                initialBody={initialBody}
                onBodyFilledChange={setHasBodyContent}
              />
            </div>

            <PostEditorSidebar
              mode={mode}
              cancelTo={cancelTo}
              pollQuestion={pollQuestion}
              pollOptions={pollOptions}
              hasExistingPoll={hasExistingPoll}
              existingPollQuestion={existingPollQuestion}
              existingPollTotalVotes={existingPollTotalVotes}
              deactivatePoll={deactivatePoll}
              canPublish={canPublish}
              isSubmitting={isSubmitting}
              onPollQuestionChange={setPollQuestion}
              onPollOptionChange={(clientKey, value) => {
                setPollOptions((current) =>
                  current.map((option) =>
                    option.clientKey === clientKey
                      ? { ...option, text: value }
                      : option,
                  ),
                )
              }}
              onAddPollOption={() => {
                setPollOptions((current) => [...current, createPollOptionDraft()])
              }}
              onRemovePollOption={(clientKey) => {
                setPollOptions((current) =>
                  current.filter((option) => option.clientKey !== clientKey),
                )
              }}
              onDeactivatePollChange={setDeactivatePoll}
              onPublish={() => {
                void handlePublish()
              }}
            />
          </div>
        </div>
      </div>
    </main>
  )
}
